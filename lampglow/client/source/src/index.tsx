import { Checkbox, definePlugin } from 'volt-plugin-sdk';
import { Glow } from './glow';
import { messages } from './messages.gen';

const ASK_DELAY_MS = 250;

let glow: Glow | null = null;

/** The client part of Lamp Glow. The server part tells which furni are lamps, and this part draws their light. */
export default definePlugin({
    activate(volt) {
        const light = (glow = new Glow());
        /** Whether a furni type is a lamp. The interaction belongs to the type, so one answer counts for every furni of it. */
        const types = new Map<number, boolean>();
        /** The furni of types that the server part did not tell about yet. */
        const unknown = new Map<number, number>();
        let room = 0;
        let asked = false;

        const ask = async () => {
            const asksFor = room;

            asked = false;

            const answer = await volt.messages.request(messages.lamps, {}).catch(() => null);

            if (!answer || room !== asksFor) return;

            const lamps = new Set(answer.furni);

            light.configure({ brightness: answer.brightness / 100, reach: answer.reach, roomDim: answer.roomDim / 100 });

            for (const [id, type] of unknown) if (lamps.has(id)) types.set(type, true);

            for (const [id, type] of unknown) {
                if (types.get(type)) light.addLamp(id);
                else types.set(type, false);
            }

            unknown.clear();
        };

        const leave = (roomId: number) => {
            room = roomId;
            unknown.clear();
            light.clear();
        };

        volt.events.on('room.entered', ({ roomId }) => {
            if (roomId !== room) leave(roomId);
        });
        volt.events.on('room.left', () => leave(0));
        volt.events.on('furni.removed', ({ id }) => light.removeLamp(id));
        volt.events.on('furni.placed', ({ id, kind, typeId }) => {
            if (kind !== 'floor') return;

            const isLamp = types.get(typeId);

            if (isLamp) light.addLamp(id);

            if (isLamp !== undefined) return;

            unknown.set(id, typeId);

            if (asked) return;

            asked = true;
            volt.timers.after(ASK_DELAY_MS, () => void ask());
        });

        light.setEnabled(volt.settings.get('light', true));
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
