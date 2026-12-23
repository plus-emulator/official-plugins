import { definePlugin, Window } from 'volt-plugin-sdk';
import { CategoryWindow, type Opened } from './CategoryWindow';
import { messages } from './messages.gen';
import { type Typers, TypingLine, typingSender } from './typing';
import './style.css';

/** How long a typing notice stays without a new one. The friend sends a new one while it keeps typing. */
const TYPING_SHOWN_MS = 8000;

/** The client part of friend categories. The hotel shows the categories in the friend list; this part edits them and shows typing in the chat. */
export default definePlugin({
    activate(volt) {
        const opened = volt.store<Opened | null>(null);
        const typers = volt.store<Typers>(new Map());

        volt.windows.register('friendcategories.window', () => (
            <Window title={volt.text('friendcategories.title')} width={300}>
                <CategoryWindow volt={volt} opened={opened} />
            </Window>
        ));

        volt.menus.add({
            id: 'friendcategories.menu',
            menu: 'friend',
            label: 'friendcategories.menu',
            onClick: (friend) => {
                opened.set({ friendId: friend.userId, friendName: friend.name, run: (opened.get()?.run ?? 0) + 1 });
                volt.windows.open('friendcategories.window');
            }
        });

        volt.messages.on(messages.typing, ({ friend, name, typing }) => {
            const next = new Map(typers.get());

            if (typing) next.set(friend, { name, until: Date.now() + TYPING_SHOWN_MS });
            else next.delete(friend);

            typers.set(next);

            if (typing) volt.timers.after(TYPING_SHOWN_MS + 50, () => {
                const seen = typers.get().get(friend);

                if (seen && seen.until <= Date.now()) {
                    const later = new Map(typers.get());
                    later.delete(friend);
                    typers.set(later);
                }
            });
        });

        const send = typingSender((friend, typing) => volt.messages.send(messages.type, { friend, typing }), (ms, callback) => volt.timers.after(ms, callback));

        volt.screen.add({
            id: 'friendcategories.typing',
            place: 'messenger',
            component: ({ friendId, text }) => <TypingLine volt={volt} typers={typers} friendId={friendId} text={text} send={send} />
        });
    }
});
