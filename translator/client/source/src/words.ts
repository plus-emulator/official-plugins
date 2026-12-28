import type { VoltPluginApi } from 'volt-plugin-sdk';
import { texts as textFiles } from '../plugin.json';

type Table = Readonly<Record<string, string>>;

const isTable = (value: unknown): value is Table => typeof value === 'object' && value !== null && Object.values(value).every((text) => typeof text === 'string');

const loadTable = async (url: string): Promise<Table> => {
    try {
        const table: unknown = await (await fetch(url)).json();

        return isTable(table) ? table : {};
    } catch {
        return {};
    }
};

/**
 * The plugin's own texts in the language of the player. `volt.text` gives them in the language of the hotel, and that is not
 * the language of the player who needs this plugin. It stays the fall-back.
 */
export const createWords = (volt: VoltPluginApi) => {
    const table = volt.store<Table>({});
    let current = '';

    const say = (key: string, values: Record<string, string> = {}) => {
        const own = table.get()[key];

        return own === undefined ? volt.text(key, values) : own.replace(/%(\w+)%/g, (whole, name: string) => values[name] ?? whole);
    };

    return {
        say,
        /** A React hook: `say`, and a new drawing when the texts of another language arrive. */
        use: () => {
            table.use();

            return say;
        },
        setLanguage: async (language: string) => {
            if (language === current) return;

            current = language;

            const file = Object.entries(textFiles).find(([code]) => code === language.split('-')[0])?.[1];
            const loaded = file ? await loadTable(volt.asset(file)) : {};

            if (language === current) table.set(loaded);
        }
    };
};

export type Words = ReturnType<typeof createWords>;
