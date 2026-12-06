import { definePlugin } from 'volt-plugin-sdk';
import { CommandList } from './CommandList';
import { completion, freshState, type ListState, listView } from './commands';
import { type CommandView, messages } from './messages.gen';
import './style.css';

export default definePlugin({
    activate(volt) {
        const commands = volt.store<readonly CommandView[]>([]);
        const state = volt.store<ListState>(freshState(''));
        let asking = false;

        // The rank of a player can change at any time, so the list is asked again for each command the player starts.
        const refresh = async () => {
            if (asking) return;

            asking = true;

            try {
                commands.set((await volt.messages.request(messages.commands, {})).commands);
            } catch {
                // The last list stays.
            } finally {
                asking = false;
            }
        };

        const pick = (command: CommandView) => volt.chat.field.setText(completion(command));
        const highlight = (text: string, name: string) => state.set({ text, highlight: name, closed: false });

        volt.chat.field.onKey(({ key, shiftKey, text }) => {
            const view = listView(text, true, commands.get(), state.get());

            if (!view.open || (key === 'Tab' && shiftKey)) return false;

            const count = view.options.length;
            const active = view.options[view.active];

            switch (key) {
                case 'ArrowDown':
                    highlight(text, view.options[(view.active + 1) % count].name);
                    return true;
                case 'ArrowUp':
                    highlight(text, view.options[(view.active + count - 1) % count].name);
                    return true;
                case 'Tab':
                    pick(active);
                    return true;
                case 'Enter':
                    // Enter sends what the player typed, unless the highlight shows another command: then it only puts that command in the field.
                    if (active.name === view.word) return false;

                    pick(active);
                    return true;
                case 'Escape':
                    state.set({ ...state.get(), text, closed: true });
                    return true;
            }

            return false;
        });

        volt.screen.add({
            id: 'commandlist.list',
            place: 'chat-field',
            component: () => <CommandList volt={volt} commands={commands} state={state} refresh={refresh} pick={pick} highlight={highlight} />
        });
    }
});
