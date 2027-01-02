import type { ChatReceived, PluginTimer, VoltPluginApi } from 'volt-plugin-sdk';
import type { ChatKind, LineMessage } from './messages.gen';

const TICK_MS = 500;
/** Seven seconds: the server part sends a translation up to its longest timeout plus one second after the line. Ticks stand still while the page is frozen, so a slow device does not lose what arrives in that time. */
const MOST_TICKS = 14;

/** Values that wait for their other half. The oldest one that fits goes first, and each one is given once. */
const createWaiting = <T>(volt: VoltPluginApi) => {
    let items: { value: T; ticks: number }[] = [];
    let timer: PluginTimer | null = null;

    const startTick = () => {
        if (items.length) timer ??= volt.timers.after(TICK_MS, tick);
    };

    const tick = () => {
        timer = null;
        items = items.map(({ value, ticks }) => ({ value, ticks: ticks + 1 })).filter(({ ticks }) => ticks < MOST_TICKS);
        startTick();
    };

    return {
        add: (value: T) => {
            items.push({ value, ticks: 0 });
            startTick();
        },
        take: (fits: (value: T) => boolean) => {
            const index = items.findIndex(({ value }) => fits(value));

            return index < 0 ? undefined : items.splice(index, 1)[0].value;
        },
        clear: () => {
            items = [];
        }
    };
};

type Line = Pick<ChatReceived, 'id' | 'userId' | 'text' | 'kind'>;
type Translation = Omit<LineMessage, 'from'>;

const KINDS: Record<ChatKind, ChatReceived['kind']> = { Talk: 'chat', Shout: 'shout', Whisper: 'whisper' };

const belongTogether = (line: Line, translation: Translation) =>
    line.userId === translation.sender && line.text === translation.text && line.kind === KINDS[translation.kind];

/** Puts a translation in the place of its chat line, whichever of the two comes first. */
export const createChatLines = (volt: VoltPluginApi) => {
    const lines = createWaiting<Line>(volt);
    const translations = createWaiting<Translation>(volt);
    let isOn = false;

    /** An empty translation is for a line that must stay as it is. It still belongs to its line, so that no other translation goes there. */
    const show = (line: Line, { translation }: Translation) => {
        if (translation) volt.chat.lines.setText(line.id, translation);
    };

    const clear = () => {
        lines.clear();
        translations.clear();
    };

    volt.events.on('room.entered', clear);
    volt.events.on('room.left', clear);
    volt.events.on('chat.received', (line) => {
        if (!isOn) return;

        const translation = translations.take((waiting) => belongTogether(line, waiting));

        if (translation) show(line, translation);
        else lines.add(line);
    });

    return {
        setOn: (on: boolean) => {
            isOn = on;

            if (!on) clear();
        },
        translate: (translation: Translation) => {
            if (!isOn || translation.room !== volt.state.room.get()?.roomId) return;

            const line = lines.take((waiting) => belongTogether(waiting, translation));

            if (line) show(line, translation);
            else translations.add(translation);
        }
    };
};
