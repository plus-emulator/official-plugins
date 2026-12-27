import { definePlugin } from 'volt-plugin-sdk';
import { GetEventDispatcher, GetRoomSessionManager, RoomSessionChatEvent } from 'volt-plugin-sdk/renderer';
import { Bar, mayUse } from './Bar';
import { createCatalogue } from './catalogue';
import { createPlacing, type Height } from './placing';
import { createProfiles } from './profiles';
import './style.css';

let dispose: (() => void) | null = null;

/** Shows the player a whisper that no one else gets. */
const whisper = (text: string) => {
    const session = GetRoomSessionManager().viewerSession;

    if (session) GetEventDispatcher().dispatchEvent(new RoomSessionChatEvent(RoomSessionChatEvent.CHAT_EVENT, session, session.ownRoomIndex, text, RoomSessionChatEvent.CHAT_TYPE_WHISPER));
};

/** The client part of the build bar: slots with Builders Club furni that a player places with one click each. */
export default definePlugin({
    activate(volt) {
        const height = volt.store<Height>(volt.storage.get<Height>('height', { on: false, value: 0 }));
        const shown = volt.store(volt.storage.get('shown', true));
        const profiles = createProfiles(volt);
        const placing = createPlacing(volt, height);
        const parts = { volt, profiles, placing, height, catalogue: createCatalogue() };

        dispose = placing.dispose;

        const Shown = () => (shown.use() ? <Bar {...parts} /> : null);

        volt.screen.add({ id: 'buildbar.bar', place: 'room', component: Shown });
        volt.roomTools.add({
            id: 'buildbar.tool',
            icon: volt.asset('img/icon.png'),
            label: 'buildbar.title',
            onClick: () => {
                if (!mayUse(volt.state.room.get())) return whisper(volt.text('buildbar.no.permission'));

                shown.set(!shown.get());
                volt.storage.set('shown', shown.get());
            }
        });
        volt.events.on('room.left', placing.stop);
    },
    deactivate() {
        dispose?.();
        dispose = null;
    }
});
