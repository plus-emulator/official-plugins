import type { PluginStore, RoomAvatar, VoltPluginApi } from 'volt-plugin-sdk';
import { CatchPop, FightHud } from './Fight';
import { weightText } from './fish';
import { FishArt, FloatArt } from './FishArt';
import type { FishView } from './messages.gen';
import type { AnglerSeen, Session } from './session';

interface OverheadProps {
    volt: VoltPluginApi;
    target: RoomAvatar;
    anglers: PluginStore<ReadonlyMap<number, AnglerSeen>>;
    fish: PluginStore<readonly FishView[]>;
    session: PluginStore<Session>;
    land(cast: number, caught: boolean): void;
}

/** The own avatar: the fight while a fish is on the line, then the landed fish. Null when it shows what the room sees. */
const Own = ({ volt, session, fish, land }: Pick<OverheadProps, 'volt' | 'session' | 'fish' | 'land'>) => {
    const now = session.use();
    const allFish = fish.use();

    if (now.phase === 'fight' || now.phase === 'landing') {
        return <FightHud volt={volt} cast={now.cast} view={now.fight} landing={now.phase === 'landing'} onEnd={(caught) => land(now.cast, caught)} />;
    }

    if (now.phase === 'caught') {
        const landed = allFish.find((one) => one.id === now.catch.fishId);

        return landed ? <CatchPop volt={volt} fish={landed} caught={now.catch} /> : null;
    }

    return null;
};

/** Above each player who fishes: the float on the water, the "!" of a fight, the fish they hold up, or the splash of an escape. */
export const Overhead = ({ volt, target, anglers, fish, session, land }: OverheadProps) => {
    const seen = anglers.use().get(target.id);
    const allFish = fish.use();
    const own = session.use();

    if (target.kind !== 'user') return null;

    if (target.isOwn && (own.phase === 'fight' || own.phase === 'landing' || own.phase === 'caught')) {
        return <Own volt={volt} session={session} fish={fish} land={land} />;
    }

    if (!seen) return null;

    switch (seen.phase) {
        case 'Waiting':
            return (
                <div className="fishing-over" data-phase="waiting" aria-hidden="true">
                    <FloatArt className="fishing-over__float" />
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
                    <FishArt fish={landed} scale={2} box={80} />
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
