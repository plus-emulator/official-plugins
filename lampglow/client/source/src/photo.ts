import type { PhotoDrawing } from 'volt-plugin-sdk';
import { GetRoomEngine, RoomObjectCategory, RoomObjectVariable } from 'volt-plugin-sdk/renderer';
import { Glow } from './glow';
import type { LampsAnswer } from './messages.gen';

/** Draws the light of the lamps in a photo. The player can have left the room of the photo before the server part answered. */
const draw: PhotoDrawing<LampsAnswer> = ({ roomId, data }) => {
    if (data.room !== roomId) return;

    const glow = new Glow(false);

    glow.configure({ brightness: data.brightness / 100, reach: data.reach, roomDim: data.roomDim / 100 });

    for (const { id, model } of GetRoomEngine().getRoomObjects(roomId, RoomObjectCategory.FLOOR)) {
        const typeId = model.getValue<number>(RoomObjectVariable.FURNITURE_TYPE_ID);
        const reversed = data.reversedLamps.includes(typeId);

        if (reversed || data.lamps.includes(typeId)) glow.addLamp(id, reversed);
    }

    glow.draw();

    return () => glow.destroy();
};

export default draw;
