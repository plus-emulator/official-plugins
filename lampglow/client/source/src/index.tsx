import { Checkbox, definePlugin, type PluginTimer } from 'volt-plugin-sdk';
import { GetRoomEngine, GetRoomSessionManager, RoomObjectCategory, RoomObjectOperationType, RoomObjectVariable } from 'volt-plugin-sdk/renderer';
import { Glow } from './glow';
import { messages } from './messages.gen';

const ASK_DELAY_MS = 250;
const LONGEST_WAIT_STEPS = 4;
/** Whether Wired made this furni as a copy for a moment. The server part sees no copies, so it only knows the type when the real furni is in the room too. */
const isCopy = (furniId: number) => furniId >= 2147401728 && furniId <= 2147418111;

let glow: Glow | null = null;

/** The client part of Lamp Glow. The server part tells which furni types are lamps, and this part draws their light. */
export default definePlugin({
    activate(volt) {
        const light = (glow = new Glow());
        /** What each furni type is. The interaction belongs to the type, so one answer counts for every furni of it. */
        const types = new Map<number, 'lamp' | 'reversed' | 'other'>();
        /** The furni of unknown types, with their types: those to ask for, and those in the request that runs now. */
        let unknown = new Map<number, number>();
        let asked = new Map<number, number>();
        /** The types of the copies that this room was asked about. */
        const askedCopies = new Set<number>();
        let room = 0;
        let tries = 0;
        let timer: PluginTimer | null = null;

        /** Every furni of a room comes at once, so a short wait puts them in one request. The wait grows after a request that failed. */
        const askSoon = () => {
            if (timer || asked.size || !unknown.size) return;

            timer = volt.timers.after(ASK_DELAY_MS * 4 ** Math.min(tries, LONGEST_WAIT_STEPS), () => void ask());
        };

        const ask = async () => {
            const batch = (asked = unknown);

            timer = null;
            unknown = new Map();

            const answer = await volt.messages.request(messages.lamps, {}).catch(() => null);

            if (batch !== asked) return;

            asked = new Map();

            if (answer?.room === room) {
                tries = 0;
                light.configure({ brightness: answer.brightness / 100, reach: answer.reach, roomDim: answer.roomDim / 100 });

                for (const typeId of answer.lamps) types.set(typeId, 'lamp');
                for (const typeId of answer.reversedLamps) types.set(typeId, 'reversed');

                for (const [id, typeId] of batch) if (!types.has(typeId) && !isCopy(id)) types.set(typeId, 'other');

                meetAll();
            } else {
                tries++;
                unknown = new Map([...batch, ...unknown]);
            }

            askSoon();
        };

        const meet = (id: number, typeId: number) => {
            const type = types.get(typeId);

            if (type === 'lamp' || type === 'reversed') return light.addLamp(id, type === 'reversed');
            if (type || (isCopy(id) && askedCopies.has(typeId))) return;
            if (isCopy(id)) askedCopies.add(typeId);

            unknown.set(id, typeId);
            askSoon();
        };

        const meetAll = () => {
            const held = GetRoomEngine().getSelectedRoomObjectData(room);

            for (const { id, model } of GetRoomEngine().getRoomObjects(room, RoomObjectCategory.FLOOR)) {
                if (held?.operation !== RoomObjectOperationType.OBJECT_PLACE || held.id !== id) meet(id, model.getValue<number>(RoomObjectVariable.FURNITURE_TYPE_ID));
            }
        };

        const enter = (roomId: number) => {
            timer?.cancel();
            timer = null;
            unknown = new Map();
            asked = new Map();
            askedCopies.clear();
            room = roomId;
            tries = 0;
            light.clear();
        };

        volt.events.on('room.entered', ({ roomId }) => {
            if (roomId !== room) enter(roomId);
        });
        volt.events.on('room.left', () => enter(0));
        volt.events.on('furni.removed', ({ id, kind }) => {
            if (kind !== 'floor') return;

            unknown.delete(id);
            asked.delete(id);
            light.removeLamp(id);
        });
        volt.events.on('furni.placed', ({ id, kind, typeId }) => {
            if (kind === 'floor') meet(id, typeId);
        });

        light.setEnabled(volt.settings.get('light', true));

        // Volt can start the plugin while the player is in a room, and it does not tell about the furni that are there already.
        room = GetRoomSessionManager().viewerSession?.roomId ?? 0;
        meetAll();

        volt.settings.addTab({
            id: 'lampglow.settings',
            label: 'lampglow.settings',
            component: () => (
                <Checkbox
                    checked={volt.settings.use('light', true)}
                    label={volt.text('lampglow.settings.light')}
                    onChange={(value) => {
                        volt.settings.set('light', value);
                        light.setEnabled(value);
                    }}
                />
            )
        });
    },

    deactivate() {
        glow?.destroy();
        glow = null;
    }
});
