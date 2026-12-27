import type { VoltPluginApi } from 'volt-plugin-sdk';
import { GetRoomEngine } from 'volt-plugin-sdk/renderer';
import { LocalizeText } from 'volt-plugin-sdk/volt';

interface Kind {
    readonly typeId: number;
    readonly wall: boolean;
    readonly param: string;
}

/** The name, class name and icon of a furni. All posters are one furni: the extra value says which one. */
export const lookOf = (volt: VoltPluginApi, { typeId, wall, param }: Kind) => {
    const furni = volt.gameData.furni(typeId, wall ? 'wall' : 'floor');
    const isPoster = wall && furni?.className === 'poster' && param !== '';

    return {
        name: isPoster ? LocalizeText(`poster_${param}_name`) : (furni?.name ?? ''),
        className: furni?.className ?? '',
        icon: isPoster ? GetRoomEngine().getFurnitureWallIconUrl(typeId, param) : (furni?.iconUrl ?? '')
    };
};
