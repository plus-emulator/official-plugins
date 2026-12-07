import { seeded } from './fish';
import type { FightView } from './messages.gen';

/** Positions go from 0 (left edge of the water) to 1 (right edge). */
export interface FightState {
    fish: number;
    /** -1 swims left, 1 swims right. */
    facing: -1 | 1;
    dashing: boolean;
    zone: number;
    /** Where the player points. The zone follows it with the weight of the line. */
    aim: number;
    /** 0 to 1: the fish is landed at 1. */
    reel: number;
    /** 0 to 1: the fish gets away at 1. */
    strain: number;
    inZone: boolean;
    /** How hard the line pulls now, 0 to 1, for the shake of the stage. */
    tug: number;
    ended: 'caught' | 'escaped' | null;
}

/**
 * The swim of the hooked fish and the rules of the fight. The server gives the seed and the numbers. It does not play the
 * fight again; it only checks that the fish was in the zone for at least `fillMs` in total.
 */
export const createFight = (view: FightView) => {
    const random = seeded(view.seed);
    const hardness = (view.difficulty - 1) / 9;
    const cruise = 0.12 + hardness * 0.2;
    const half = view.zone / 2;

    let target = 0.5;
    let velocity = 0;
    let nextTurn = 600;
    let dashLeft = 0;
    let restLeft = 0;

    const state: FightState = { fish: 0.5, facing: 1, dashing: false, zone: 0.5, aim: 0.5, reel: 0, strain: 0, inZone: true, tug: 0, ended: null };

    /** Picks what the fish does next: swim to a new place, rest, or dash. Harder fish dash more and rest less. */
    const decide = () => {
        const roll = random();

        if (roll < 0.1 + hardness * 0.22) {
            dashLeft = 380 + random() * 320;
            target = state.fish < 0.5 ? 0.62 + random() * 0.32 : 0.06 + random() * 0.32;
        } else if (roll < 0.28 - hardness * 0.12) {
            restLeft = 500 + random() * 700;
        } else {
            const reach = 0.18 + random() * (0.3 + hardness * 0.25);
            target = Math.min(0.95, Math.max(0.05, state.fish + (random() < 0.5 ? -reach : reach)));
        }

        nextTurn = 700 + random() * (1500 - hardness * 700);
    };

    const step = (ms: number) => {
        if (state.ended) return state;

        const dt = Math.min(ms, 50);

        nextTurn -= dt;
        if (nextTurn <= 0) decide();

        if (restLeft > 0) restLeft -= dt;

        dashLeft = Math.max(0, dashLeft - dt);
        state.dashing = dashLeft > 0;

        const speed = restLeft > 0 ? cruise * 0.15 : state.dashing ? cruise * 2.6 : cruise;
        const wanted = Math.max(-speed, Math.min(speed, (target - state.fish) * 3.2));
        velocity += (wanted - velocity) * Math.min(1, dt / 160);
        state.fish = Math.min(0.97, Math.max(0.03, state.fish + (velocity * dt) / 1000));

        if (Math.abs(velocity) > 0.01) state.facing = velocity < 0 ? -1 : 1;

        // The line is heavy: the zone follows the aim with a delay, and a dash pulls it the other way.
        const pull = state.dashing ? -state.facing * 0.04 * (0.5 + hardness) : 0;
        state.zone += (state.aim - state.zone) * Math.min(1, dt / 90) + (pull * dt) / 1000;
        state.zone = Math.min(1 - half, Math.max(half, state.zone));

        state.inZone = Math.abs(state.fish - state.zone) <= half;
        state.tug += ((state.dashing ? 1 : state.inZone ? 0 : 0.45) - state.tug) * Math.min(1, dt / 120);

        if (state.inZone) {
            state.reel = Math.min(1, state.reel + dt / view.fillMs);
            state.strain = Math.max(0, state.strain - dt / (view.escapeMs * 1.6));
        } else {
            state.reel = Math.max(0, state.reel - dt / (view.fillMs * 5));
            state.strain = Math.min(1, state.strain + dt / view.escapeMs);
        }

        if (state.reel >= 1) state.ended = 'caught';
        else if (state.strain >= 1) state.ended = 'escaped';

        return state;
    };

    return { state, step };
};
