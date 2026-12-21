import type { VoltPluginApi } from 'volt-plugin-sdk';
import type { RewardLine, StateMessage, VerifyAnswer, VoteOutcome } from './messages.gen';

/** What the vote window shows. Every view but `checking` accepts a vote token from the vote page that this client opened. */
export type View =
    | { kind: 'main' }
    | { kind: 'frame'; url: string; at: number }
    | { kind: 'waiting' }
    | { kind: 'checking' }
    | { kind: 'result'; answer: VerifyAnswer }
    | { kind: 'problem'; code: string };

export const TOKEN_MESSAGE = 'habboretros.vote';
export const RECEIVED_MESSAGE = 'habboretros.received';

/** HabboRetros does not say how long a token is, so the plugin allows a long one. return.html and the server part use the same rule. */
const TOKEN_SHAPE = /^[A-Za-z0-9._~-]{1,2048}$/;

export const isVoteMessage = (data: unknown): data is { type: string; token: string } =>
    typeof data === 'object' &&
    data !== null &&
    (data as { type?: unknown }).type === TOKEN_MESSAGE &&
    typeof (data as { token?: unknown }).token === 'string' &&
    TOKEN_SHAPE.test((data as { token: string }).token);

/*
 * A vote in a new tab. Before the tab opens, the client writes an attempt with the player's name. The new tab gets a copy of the
 * session storage, so its return page knows the attempt. When the return page cannot reach the hotel tab that opened it, it keeps
 * the token under that attempt, and only a client of the same player takes it, within 10 minutes. return.html uses the same keys.
 */
const ATTEMPT = 'habboretros.attempt.';
const KEPT_TOKEN = 'habboretros.token.';
const SESSION_ATTEMPT = 'habboretros.attempt';
const ATTEMPT_LIFE_MS = 10 * 60_000;

interface Attempt {
    player: string;
    at: number;
}

const readJson = <T>(key: string): T | null => {
    try {
        return JSON.parse(localStorage.getItem(key) ?? 'null') as T | null;
    } catch {
        return null;
    }
};

const forget = (id: string) => {
    try {
        localStorage.removeItem(ATTEMPT + id);
        localStorage.removeItem(KEPT_TOKEN + id);
    } catch {}
};

export const startAttempt = (player: string) => {
    const id = `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 10)}`;

    try {
        localStorage.setItem(ATTEMPT + id, JSON.stringify({ player: player.toLowerCase(), at: Date.now() } satisfies Attempt));
        sessionStorage.setItem(SESSION_ATTEMPT, id);
    } catch {}

    return id;
};

export const endAttempt = forget;

export const isKeptToken = (key: string | null) => key?.startsWith(KEPT_TOKEN) ?? false;

/** Takes the tokens that return pages kept for votes of this player. Attempts older than 10 minutes go away with their token. */
export const takeKeptTokens = (player: string) => {
    const tokens: string[] = [];
    let keys: string[] = [];

    try {
        keys = Object.keys(localStorage).filter((key) => key.startsWith(ATTEMPT));
    } catch {}

    for (const key of keys) {
        const id = key.slice(ATTEMPT.length);
        const attempt = readJson<Attempt>(key);
        const kept = readJson<{ token: string }>(KEPT_TOKEN + id);

        if (!attempt || Date.now() - attempt.at > ATTEMPT_LIFE_MS) forget(id);
        else if (kept && attempt.player === player.toLowerCase()) {
            forget(id);
            if (TOKEN_SHAPE.test(kept.token)) tokens.push(kept.token);
        }
    }

    return tokens;
};

/** One day on the streak track. `bonus` holds the rewards of a milestone on that day. */
export interface TrackDay {
    day: number;
    done: boolean;
    next: boolean;
    bonus: readonly RewardLine[];
}

/** Each bonus reward follows its own repeat flag. */
export const bonusOn = (state: StateMessage, day: number) =>
    state.milestones.flatMap((milestone) => milestone.rewards).filter((reward) => day === reward.day || (reward.repeat && day % reward.day === 0));

/** The first day from `from` on that has a bonus, within a year. */
export const nextBonusDay = (state: StateMessage, from: number) => {
    for (let day = from; day <= from + 365; day++) {
        if (bonusOn(state, day).length > 0) return day;
    }

    return null;
};

const LONGEST_TRACK = 7;

/** The track from the first day of the current week of the streak up to the next bonus day, at most seven days. */
export const streakTrack = (state: StateMessage): TrackDay[] => {
    const next = state.nextDay;
    const bonusDay = nextBonusDay(state, next);
    const last = bonusDay !== null && bonusDay - next < LONGEST_TRACK ? bonusDay : next + LONGEST_TRACK - 1;
    const first = Math.max(1, last - LONGEST_TRACK + 1);
    const days: TrackDay[] = [];

    for (let day = first; day <= last; day++) days.push({ day, done: day < next, next: day === next, bonus: bonusOn(state, day) });

    return days;
};

const pad = (value: number) => String(value).padStart(2, '0');

/** `23 h 41 min`, `41 min` or `less than a minute`. */
export const timeLeft = (volt: VoltPluginApi, until: Date, now = Date.now()) => {
    const minutes = Math.max(0, Math.ceil((until.getTime() - now) / 60_000));
    const hours = Math.floor(minutes / 60);

    if (minutes < 1) return volt.text('habboretros.time.soon');
    if (hours === 0) return volt.text('habboretros.time.minutes', { minutes });

    return volt.text('habboretros.time.hours', { hours, minutes: pad(minutes % 60) });
};

export const currencyName = (volt: VoltPluginApi, type: number) => volt.gameData.currency(type).name || volt.text('habboretros.reward.points', { type });

/** The name of a reward with its amount, such as `100 Credits` or `Fire Dragon Lamp`. */
export const rewardName = (volt: VoltPluginApi, reward: RewardLine) => {
    switch (reward.kind) {
        case 'Currency':
            return volt.text('habboretros.reward.currency', { amount: reward.amount.toLocaleString(), name: currencyName(volt, reward.currency) });
        case 'Furni': {
            const name = volt.gameData.furni(reward.furniClientId, reward.wallFurni ? 'wall' : 'floor')?.name || reward.furniName;

            return reward.amount > 1 ? volt.text('habboretros.reward.furni_many', { amount: reward.amount, name }) : name;
        }
        case 'Badge':
            return volt.gameData.badge(reward.badge).name || volt.text('habboretros.reward.badge', { code: reward.badge });
        case 'Effect':
            return volt.text('habboretros.reward.effect', { id: reward.effectId, minutes: Math.max(1, Math.round(reward.effectSeconds / 60)) });
    }
};

/** Outcomes that are a problem of the player's vote, not of the hotel, use their own text. */
export const OUTCOME_KEYS: Record<VoteOutcome, string> = {
    Granted: 'habboretros.result.granted',
    Pending: 'habboretros.outcome.pending',
    Rejected: 'habboretros.outcome.rejected',
    AlreadyUsed: 'habboretros.outcome.already_used',
    SharedConnection: 'habboretros.outcome.shared_connection',
    SetupNeedsCheck: 'habboretros.outcome.setup_needs_check',
    StaffCheck: 'habboretros.outcome.staff_check',
    AlreadyRewarded: 'habboretros.outcome.already_rewarded',
    Expired: 'habboretros.outcome.expired',
    Invalid: 'habboretros.outcome.invalid',
    WrongServer: 'habboretros.outcome.wrong_server',
    NotConfigured: 'habboretros.outcome.not_configured',
    Unreachable: 'habboretros.outcome.unreachable',
    RateLimited: 'habboretros.outcome.rate_limited',
    SlowDown: 'habboretros.outcome.slow_down'
};

/** The address HabboRetros sends the player back to. It has no query, so it stays the same for every version of the plugin. */
export const returnUrl = (volt: VoltPluginApi) => {
    const url = new URL(volt.asset('return.html'), window.location.href);

    url.search = '';

    return url.href;
};

export const formatClock = (date: Date) => date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
