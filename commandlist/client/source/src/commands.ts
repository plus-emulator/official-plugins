import type { CommandView } from './messages.gen';

/** The list opens from two letters on, so one-letter smileys such as `:D` and `:P` still go to the room with Enter. */
const SHORTEST_WORD = 2;

/** The command word that the player types, in lower case and without the colon, or null when the text is no command word yet. */
export const typedWord = (text: string): string | null => {
    if (!text.startsWith(':') || /\s/.test(text)) return null;

    const word = text.slice(1).toLowerCase();

    return word.length >= SHORTEST_WORD ? word : null;
};

/** The commands that start with the word. The server part sorts by name, so an exact match comes first. */
export const matching = (commands: readonly CommandView[], word: string) => commands.filter((command) => command.name.startsWith(word));

/** The text that a pick puts in the field. A command that takes words gets a space, so the player types on. */
export const completion = (command: CommandView) => `:${command.name}${command.usage ? ' ' : ''}`;

/** The hotel writes words as `%message%`, plugins as `<message>`. The list shows both as `<message>`. */
export const usageHint = (usage: string) => usage.replace(/%([^%\s]+)%/g, '<$1>').trim();

/** The highlight and the Escape of the player belong to one text. The list part starts a new state when the text changes. */
export interface ListState {
    text: string;
    /** The name of the highlighted command, or empty for the first option. */
    highlight: string;
    /** True after Escape. */
    closed: boolean;
}

export const freshState = (text: string): ListState => ({ text, highlight: '', closed: false });

export interface ListView {
    open: boolean;
    word: string;
    options: readonly CommandView[];
    active: number;
}

export const listView = (text: string, focused: boolean, commands: readonly CommandView[], state: ListState): ListView => {
    const own = state.text === text ? state : freshState(text);
    const word = focused && !own.closed ? typedWord(text) : null;
    const options = word === null ? [] : matching(commands, word);

    return { open: options.length > 0, word: word ?? '', options, active: Math.max(0, options.findIndex((command) => command.name === own.highlight)) };
};
