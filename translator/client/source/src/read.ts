import type { LineMessage, StateMessage, TextsMessage } from './messages.gen';

const MODES = ['Off', 'Chat', 'Ui', 'Both'];
const CHAT_KINDS = ['Talk', 'Shout', 'Whisper'];
const LANGUAGE_CODE = /^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}$/;
const TEXT_HASH = /^[0-9a-f]{16}$/;
/** Volt takes no longer text for a chat line. */
const LONGEST_LINE = 1_000;

const fieldsOf = (body: unknown) => (typeof body === 'object' && body !== null ? body : {}) as Record<string, unknown>;
const isCode = (value: unknown): value is string => typeof value === 'string' && LANGUAGE_CODE.test(value);
const isId = (value: unknown): value is number => Number.isSafeInteger(value) && (value as number) > 0;
const isText = (value: unknown): value is string => typeof value === 'string' && value.length <= LONGEST_LINE;
const isLine = (value: unknown): value is string => isText(value) && value.length > 0;

/** Each function gives null for a message that is not as the server part writes it. */
export const readState = (body: unknown): StateMessage | null => {
    const { mode, languages, language, chat, hotelLanguage, picked, textsPerMinute } = fieldsOf(body);

    if (!MODES.includes(mode as string) || !Array.isArray(languages) || !languages.every(isCode) || typeof chat !== 'boolean') return null;

    const offered = (value: unknown) => (isCode(value) && languages.includes(value) ? value : '');

    if (mode !== 'Off' && !offered(language)) return null;

    return {
        mode: mode as StateMessage['mode'],
        languages: [...new Set(languages)],
        language: offered(language),
        chat,
        // An empty hotel language means that it is not known. Then the plugin leaves the hotel texts alone.
        hotelLanguage: offered(hotelLanguage),
        picked: picked !== false,
        textsPerMinute: isId(textsPerMinute) ? textsPerMinute : 0
    };
};

export const readLine = (body: unknown): Omit<LineMessage, 'from'> | null => {
    const { sender, room, kind, text, translation } = fieldsOf(body);

    if (!isId(sender) || !isId(room) || !CHAT_KINDS.includes(kind as string) || !isLine(text) || !isText(translation)) return null;

    return { sender, room, kind: kind as LineMessage['kind'], text, translation };
};

export const readTexts = (body: unknown): TextsMessage | null => {
    const { hotelLanguage, language, texts } = fieldsOf(body);

    if (!isCode(hotelLanguage) || !isCode(language) || !Array.isArray(texts)) return null;

    const answers = texts.map((answer) => {
        const { hash, text } = fieldsOf(answer);

        return typeof hash === 'string' && TEXT_HASH.test(hash) && typeof text === 'string' ? { hash, text } : null;
    });

    return answers.every((answer) => answer !== null) ? { hotelLanguage, language, texts: answers } : null;
};
