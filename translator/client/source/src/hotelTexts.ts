import type { PluginHandle, PluginTimer, VoltPluginApi } from 'volt-plugin-sdk';
import { textHash } from './hash';
import { messages, type StateMessage, type TextsMessage } from './messages.gen';
import { createTextCache, type TextCache } from './textCache';

/** The server part takes no more in one message. */
const MOST_HASHES = 300;
const SEND_EVERY_MS = 500;
/** How long a text waits for its answer before it is asked again. After the last wait, the plugin stops asking for it. */
const ASK_AGAIN_AFTER_MS = [30_000, 120_000];

/** A little more than the minute of the server part, because a message can travel faster than the one before it. */
const MINUTE_MS = 61_000;

/** Counts the hashes that went out in the last minute, for all languages together as the server part does. */
const createPace = (volt: VoltPluginApi, onRoom: () => void) => {
    let most = 0;
    let sent = 0;

    return {
        /** Sets the most hashes for a minute. 0 means no limit. */
        limit: (textsPerMinute: number) => {
            most = textsPerMinute;
        },
        room: () => (most === 0 ? Infinity : Math.max(most - sent, 0)),
        take: (hashes: number) => {
            sent += hashes;
            volt.timers.after(MINUTE_MS, () => {
                sent -= hashes;
                onRoom();
            });
        }
    };
};

type Pace = ReturnType<typeof createPace>;

/** The name or description of furni that nobody wrote yet, such as `hween_c21_chair desc`. The server part never translates it. */
const PLACEHOLDER = /^[a-zA-Z\d*]+(?:_[a-zA-Z\d*]+)+ (?:desc|name)$/;

/** The work for one language. A change of the language or of the hotel language ends it, and a new one starts with nothing in memory. */
const startSession = (volt: VoltPluginApi, cache: TextCache, pace: Pace, hotelLanguage: string, language: string) => {
    // A translation belongs to the language that it was made from.
    const saved = `${hotelLanguage}>${language}`;
    const waiting = new Map<string, string>();
    /** The hashes to ask for. Those in the first list were never asked, those in the second list once, and so on. */
    const queues: string[][] = [[], ...ASK_AGAIN_AFTER_MS.map(() => [])];
    const timers = new Set<PluginTimer>();
    let isPausing = false;

    const after = (ms: number, run: () => void) => {
        const timer = volt.timers.after(ms, () => {
            timers.delete(timer);
            run();
        });

        timers.add(timer);
    };

    const askNext = () => {
        const asked = queues.findIndex((queue) => queue.length > 0);

        if (isPausing || asked < 0 || pace.room() === 0) return;

        const hashes = queues[asked].splice(0, Math.min(MOST_HASHES, pace.room()));

        pace.take(hashes.length);
        volt.messages.send(messages.textsAsk, { hashes });
        isPausing = true;
        after(SEND_EVERY_MS, () => {
            isPausing = false;
            askNext();
        });

        if (asked === ASK_AGAIN_AFTER_MS.length) return;

        after(ASK_AGAIN_AFTER_MS[asked], () => {
            queues[asked + 1].push(...hashes.filter((hash) => waiting.has(hash)));
            askNext();
        });
    };

    const show = (translations: [source: string, text: string][]) => {
        if (translations.length) volt.hotelTexts.replace(Object.fromEntries(translations));
    };

    return {
        hotelLanguage,
        language,
        askNext,
        add: (sources: string[]) => {
            const known: [string, string][] = [];

            for (const source of sources) {
                if (PLACEHOLDER.test(source)) continue;

                const hash = textHash(source);
                const text = cache.get(saved, hash);

                if (text !== undefined) known.push([source, text]);
                else if (!waiting.has(hash)) {
                    waiting.set(hash, source);
                    queues[0].push(hash);
                }
            }

            show(known);
            askNext();
        },
        answer: ({ hotelLanguage: from, language: to, texts }: TextsMessage) => {
            if (from !== hotelLanguage || to !== language) return;

            const translations: [string, string][] = [];

            for (const { hash, text } of texts) {
                const source = waiting.get(hash);

                if (source === undefined) continue;

                waiting.delete(hash);

                // An empty text means that there is no translation. Volt reports each text once, so it is not asked again.
                if (!text) continue;

                cache.put(saved, hash, text);
                translations.push([source, text]);
            }

            show(translations);
        },
        /** Gives the texts that still have no answer. */
        stop: () => {
            for (const timer of timers) timer.cancel();

            volt.hotelTexts.clear();

            return [...waiting.values()];
        }
    };
};

/** Shows the texts of the hotel in the language of the player, when the hotel offers that. */
export const createHotelTexts = (volt: VoltPluginApi) => {
    const cache = createTextCache(volt);
    const pace = createPace(volt, () => session?.askNext());
    let session: ReturnType<typeof startSession> | null = null;
    let drawn: string[] = [];
    let listener: PluginHandle | null = null;

    const listen = () => {
        // Volt reports a text once, so the texts that come before a language is picked are kept for that moment.
        listener ??= volt.hotelTexts.onMissing((texts) => (session ? session.add(texts) : drawn.push(...texts)));
    };

    listen();

    return {
        setState: ({ mode, language, hotelLanguage, textsPerMinute }: StateMessage) => {
            pace.limit(textsPerMinute);

            const isOffered = (mode === 'Ui' || mode === 'Both') && hotelLanguage !== '';
            const wanted = isOffered && language !== hotelLanguage ? language : null;

            if (session && (session.language !== wanted || session.hotelLanguage !== hotelLanguage)) {
                // Volt draws again only when a translation was on the screen, so the open texts go to the next language.
                drawn = session.stop();
                session = null;
            }

            if (!isOffered) {
                listener?.remove();
                listener = null;
                drawn = [];
                return;
            }

            listen();

            if (wanted === null) return;

            if (session) {
                session.askNext();
                return;
            }

            const newestFirst = drawn.reverse();

            drawn = [];
            session = startSession(volt, cache, pace, hotelLanguage, wanted);
            session.add(newestFirst);
        },
        answer: (message: TextsMessage) => session?.answer(message)
    };
};
