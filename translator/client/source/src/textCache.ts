import type { PluginTimer, VoltPluginApi } from 'volt-plugin-sdk';

const STORAGE_KEY = 'texts';
/** 200 KB. The browser keeps two bytes for each character. */
const MOST_CHARACTERS = 100 * 1024;
const SAVE_AFTER_MS = 5_000;

const isEntry = (entry: unknown): entry is [string, string] => Array.isArray(entry) && entry.length === 2 && entry.every((part) => typeof part === 'string');
const keyOf = (language: string, hash: string) => `${language} ${hash}`;
/** The characters of an entry in the saved JSON, with its comma. */
const sizeOf = (key: string, text: string) => JSON.stringify([key, text]).length + 1;

/** The translations of hotel texts that this device keeps, for all languages together. The one that was not used for the longest time leaves first. */
export const createTextCache = (volt: VoltPluginApi) => {
    let texts: Map<string, string> | null = null;
    let size = 0;
    let saveTimer: PluginTimer | null = null;

    const load = () => {
        if (texts) return texts;

        const saved = volt.storage.get<unknown>(STORAGE_KEY, []);

        texts = new Map();

        for (const [key, text] of Array.isArray(saved) ? saved.filter(isEntry) : []) add(key, text);

        return texts;
    };

    const drop = (key: string, text: string) => {
        load().delete(key);
        size -= sizeOf(key, text);
    };

    /** Puts the text at the end, as the newest one. */
    const add = (key: string, text: string) => {
        const old = load().get(key);

        if (old !== undefined) drop(key, old);

        load().set(key, text);
        size += sizeOf(key, text);
    };

    const save = () => {
        saveTimer = null;
        volt.storage.set(STORAGE_KEY, [...load()]);
    };

    return {
        get: (language: string, hash: string) => {
            const key = keyOf(language, hash);
            const text = load().get(key);

            if (text !== undefined) add(key, text);

            return text;
        },
        put: (language: string, hash: string, text: string) => {
            add(keyOf(language, hash), text);

            for (const [key, oldest] of load()) {
                if (size <= MOST_CHARACTERS) break;

                drop(key, oldest);
            }

            saveTimer ??= volt.timers.after(SAVE_AFTER_MS, save);
        }
    };
};

export type TextCache = ReturnType<typeof createTextCache>;
