import type { AnglerPhase, CatchView, FightView } from './messages.gen';

/** The rod of this player, from the cast to the end of the fight. The server decides each step; the client part only plays it. */
export type Session =
    | { phase: 'idle' }
    | { phase: 'casting' }
    | { phase: 'waiting'; cast: number; biteAt: number; strikeMs: number }
    | { phase: 'bite'; cast: number; until: number; strikeMs: number }
    | { phase: 'striking'; cast: number }
    | { phase: 'fight'; cast: number; fight: FightView }
    | { phase: 'landing'; cast: number; fight: FightView; caught: boolean }
    | { phase: 'caught'; catch: CatchView }
    | { phase: 'escaped' }
    /** The cast ended before a fight: the reason is a text key. */
    | { phase: 'missed'; reason: string };

/** What another player in the room does with their rod, as the overhead part shows it. */
export interface AnglerSeen {
    phase: AnglerPhase;
    fishId: number;
    grams: number;
    /** The time the phase came in, so a catch shows only for a while. */
    at: number;
}

/** The fight window is open in these phases. */
export const inWindow = (session: Session) => session.phase === 'fight' || session.phase === 'landing' || session.phase === 'caught' || session.phase === 'escaped';
