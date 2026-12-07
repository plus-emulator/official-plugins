import type { PluginStore, RoomAvatar, VoltPluginApi } from 'volt-plugin-sdk';
import { weightText } from './fish';
import { FishArt } from './FishArt';
import type { FishView } from './messages.gen';
import type { AnglerSeen } from './session';

interface OverheadProps {
    volt: VoltPluginApi;
    target: RoomAvatar;
    anglers: PluginStore<ReadonlyMap<number, AnglerSeen>>;
    fish: PluginStore<readonly FishView[]>;
}

/** Above each player who fishes: the float on the water, the splash of a bite, and the fish they hold up after a catch. */
export const Overhead = ({ volt, target, anglers, fish }: OverheadProps) => {
    const seen = anglers.use().get(target.id);
    const allFish = fish.use();

    if (target.kind !== 'user' || !seen) return null;

    switch (seen.phase) {
        case 'Waiting':
            return (
                <div className="fishing-over" data-phase="waiting" aria-hidden="true">
                    <svg viewBox="0 0 16 22" className="fishing-over__float">
                        <path d="M8 0 v5" className="fishing-bobber__stick" />
                        <path d="M2 11 a6 6 0 0 1 12 0 z" className="fishing-bobber__top" />
                        <path d="M2 11 a6 6 0 0 0 12 0 z" className="fishing-bobber__bottom" />
                    </svg>
                </div>
            );
        case 'Fighting':
            return (
                <div className="fishing-over" data-phase="fighting" aria-hidden="true">
                    <div className="fishing-over__alert">!</div>
                </div>
            );
        case 'Caught': {
            const landed = allFish.find((one) => one.id === seen.fishId);

            return landed ? (
                <div className="fishing-over" data-phase="caught" data-rarity={landed.rarity}>
                    <FishArt fish={landed} size={44} />
                    <div className="fishing-over__label">
                        {landed.name} · {weightText(seen.grams)}
                    </div>
                </div>
            ) : null;
        }
        case 'Escaped':
            return (
                <div className="fishing-over" data-phase="escaped" aria-hidden="true">
                    <div className="fishing-over__splash">
                        <i />
                        <i />
                        <i />
                    </div>
                    <div className="fishing-over__label">{volt.text('fishing.over.escaped')}</div>
                </div>
            );
        default:
            return null;
    }
};
