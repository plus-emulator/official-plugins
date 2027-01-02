import type { PluginTimer, VoltPluginApi } from 'volt-plugin-sdk';
import { textHash } from './hash';
import { messages, type StateMessage, type TextsMessage } from './messages.gen';
import { createTextCache, type TextCache } from './textCache';

/** The server part takes no more in one message. */
const MOST_HASHES = 300;
const SEND_EVERY_MS = 500;
/** How long a text waits for its answer before it is asked again. After the last wait, the plugin stops asking for it. */
const ASK_AGAIN_AFTER_MS = [5_000, 30_000, 120_000];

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
        /** The hashes that can go now. Asking again leaves the last third of the minute for texts that were never asked. */
        room: (isAgain: boolean) => (most === 0 ? Infinity : Math.max((isAgain ? Math.max(Math.floor((most * 2) / 3), 1) : most) - sent, 0)),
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
        if (isPausing) return;

        // An answer can come while its hash waits here to be asked again.
        queues.forEach((queue, index) => {
            queues[index] = queue.filter((hash) => waiting.has(hash));
        });

        const asked = queues.findIndex((queue) => queue.length > 0);
        const room = pace.room(asked > 0);

        if (asked < 0 || room === 0) return;

        const hashes = queues[asked].splice(0, Math.min(MOST_HASHES, room));

        pace.take(hashes.length);
        volt.messages.send(messages.textsAsk, { hashes });
        isPausing = true;
        after(SEND_EVERY_MS, () => {
            isPausing = false;
            askNext();
        });

        if (asked === ASK_AGAIN_AFTER_MS.length) return;

        after(ASK_AGAIN_AFTER_MS[asked], () => {
            queues[asked + 1].push(...hashes);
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
        /** Takes the texts to translate, for the next `askNext`. `isAgain` is for texts that an earlier session asked for. */
        add: (sources: string[], isAgain = false) => {
            const known: [string, string][] = [];

            for (const source of sources) {
                if (PLACEHOLDER.test(source)) continue;

                const hash = textHash(source);
                const text = cache.get(saved, hash);

                if (text !== undefined) known.push([source, text]);
                else if (!waiting.has(hash)) {
                    waiting.set(hash, source);
                    queues[isAgain ? 1 : 0].push(hash);
                }
            }

            show(known);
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
        /** Gives the texts that still have no answer: those that were never asked and those that were. */
        stop: () => {
            for (const timer of timers) timer.cancel();

            volt.hotelTexts.clear();

            const isNew = new Set(queues[0]);
            const open = [...waiting];

            return {
                drawn: open.filter(([hash]) => isNew.has(hash)).map(([, source]) => source),
                asked: open.filter(([hash]) => !isNew.has(hash)).map(([, source]) => source)
            };
        }
    };
};

/** Shows the texts of the hotel in the language of the player, when the hotel offers that. */
export const createHotelTexts = (volt: VoltPluginApi) => {
    const cache = createTextCache(volt);
    const pace = createPace(volt, () => session?.askNext());
    let session: ReturnType<typeof startSession> | null = null;
    let drawn: string[] = [];
    let asked: string[] = [];

    // Volt reports a text once, so the texts that come while nothing is translated are kept for later.
    volt.hotelTexts.onMissing((texts) => {
        if (!session) {
            drawn.push(...texts);
            return;
        }

        session.add(texts);
        session.askNext();
    });

    return {
        setState: ({ mode, language, hotelLanguage, textsPerMinute }: StateMessage) => {
            pace.limit(textsPerMinute);

            const isOffered = (mode === 'Ui' || mode === 'Both') && hotelLanguage !== '';
            const wanted = isOffered && language !== hotelLanguage ? language : null;

            if (session && (session.language !== wanted || session.hotelLanguage !== hotelLanguage)) {
                // Volt draws again only when a translation was on the screen, so the open texts go to the next language.
                ({ drawn, asked } = session.stop());
                session = null;
            }

            if (wanted === null) return;

            if (session) {
                session.askNext();
                return;
            }

            const newestFirst = drawn.reverse();
            const again = asked.reverse();

            drawn = [];
            asked = [];
            session = startSession(volt, cache, pace, hotelLanguage, wanted);
            // Volt can report a text again that was asked for before, so those go first.
            session.add(again, true);
            session.add(newestFirst);
            session.askNext();
        },
        answer: (message: TextsMessage) => session?.answer(message)
    };
};
