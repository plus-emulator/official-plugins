import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import {
    BuildersClubPlaceRoomItemMessageComposer,
    BuildersClubPlaceWallItemMessageComposer,
    GetEventDispatcher,
    GetRoomEngine,
    ObjectDataUpdateMessage,
    RoomEngineObjectEvent,
    type RoomEngineObjectPlacedEvent,
    RoomObjectCategory,
    RoomObjectPlacementSource,
    Vector3d
} from 'volt-plugin-sdk/renderer';
import { SendMessageComposer } from 'volt-plugin-sdk/volt';
import { messages, type SlotView } from './messages.gen';

export interface Height {
    readonly on: boolean;
    readonly value: number;
}

/** The server finds the offer in the Builders Club catalogue by itself. AIR sends this page from the info stand too. */
const ANY_PAGE = -1;

/** Far below the ids of Volt's own movers (an offer or an item with a minus), so Volt never takes our furni for its own. */
const FIRST_ID = -1_000_000_000;

/**
 * Holds the furni of a slot at the pointer and places one with each click, until it stops.
 * The room engine has one furni at the pointer. When Volt puts another one there, ours stops.
 */
export const createPlacing = (volt: VoltPluginApi, height: PluginStore<Height>) => {
    const held = volt.store<SlotView | null>(null);
    let id = FIRST_ID;
    let roomId = -1;
    let direction = -1;
    let ghost: unknown = null;
    let frame = 0;
    let mayPlace = () => true;

    const tell = (furni: SlotView | null) => {
        const { on, value } = height.get();

        volt.messages.send(messages.use, { typeId: furni && !furni.wall ? furni.typeId : 0, hasHeight: on, height: value, state: furni?.state ?? 0 });
    };

    const hold = (furni: SlotView) => {
        id--;
        ghost = null;

        return GetRoomEngine().processRoomObjectPlacement(
            RoomObjectPlacementSource.CATALOG,
            id,
            furni.wall ? RoomObjectCategory.WALL : RoomObjectCategory.FLOOR,
            furni.typeId,
            furni.param
        );
    };

    const isHeld = () => GetRoomEngine().getSelectedRoomObjectData(roomId)?.id === id;

    const stop = () => {
        if (!held.get()) return;

        cancelAnimationFrame(frame);
        if (isHeld()) GetRoomEngine().cancelRoomObjectInsert();
        held.set(null);
        tell(null);
    };

    /** The room engine makes the furni at the pointer when the pointer comes over the floor. It then has the standard direction and state. */
    const dress = () => {
        const furni = held.get();

        if (!furni) return;
        if (!isHeld() || GetRoomEngine().activeRoomId !== roomId) return stop();

        frame = requestAnimationFrame(dress);

        if (furni.wall) return;

        const object = GetRoomEngine().getRoomObject(roomId, id, RoomObjectCategory.FLOOR);

        if (!object) {
            ghost = null;
            return;
        }

        if (object !== ghost) {
            ghost = object;

            for (let turns = 0; turns < 8 && direction >= 0 && Math.round(object.getDirection().x / 45) % 8 !== direction; turns++) {
                if (!GetRoomEngine().rotateActiveObjectPreview(true)) break;
            }

            if (furni.state > 0) object.processUpdateMessage(new ObjectDataUpdateMessage(furni.state, null as never));
        }

        const { on, value } = height.get();
        const place = object.getLocation();

        if (on && place.z !== value) object.setLocation(new Vector3d(place.x, place.y, value));
    };

    const onPlaced = (event: RoomEngineObjectPlacedEvent) => {
        const furni = held.get();

        if (!furni || event.objectId !== id) return;

        if (event.placedInRoom && !mayPlace()) return stop();

        if (event.placedInRoom) {
            if (furni.wall) SendMessageComposer(new BuildersClubPlaceWallItemMessageComposer(ANY_PAGE, furni.offerId, furni.param, event.wallLocation));
            else {
                // A player can turn the furni at the pointer with the keys of Volt. The next one keeps that direction.
                direction = event.direction;
                SendMessageComposer(new BuildersClubPlaceRoomItemMessageComposer(ANY_PAGE, furni.offerId, furni.param, event.x, event.y, event.direction));
            }
        }

        hold(furni);
    };

    GetEventDispatcher().addEventListener(RoomEngineObjectEvent.PLACED, onPlaced);

    return {
        held,
        stop,
        start: (furni: SlotView) => {
            stop();
            roomId = GetRoomEngine().activeRoomId;
            direction = furni.direction;

            if (!hold(furni)) return;

            held.set(furni);
            tell(furni);
            frame = requestAnimationFrame(dress);
        },
        /** Asked before each furni. It tells the player why when the answer is no. */
        setCheck: (check: () => boolean) => {
            mayPlace = check;
        },
        /** Tells the server part the new height. */
        heightChanged: () => {
            if (held.get()) tell(held.get());
        },
        dispose: () => {
            stop();
            GetEventDispatcher().removeEventListener(RoomEngineObjectEvent.PLACED, onPlaced);
        }
    };
};

export type Placing = ReturnType<typeof createPlacing>;
