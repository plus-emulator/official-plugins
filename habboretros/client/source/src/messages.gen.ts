// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, fromClient, request, toClient } from 'volt-plugin-sdk';

export interface LinkAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly url: string;
}

export interface LinkRequest {}

export interface MilestoneView {
    readonly day: number;
    readonly rewards: readonly RewardLine[];
}

export type OpenIn = 'Window' | 'Tab';

export interface OpenMessage {
    readonly view: WindowView;
}

export type PopupMode = 'EveryLogin' | 'Daily' | 'Never';

export type RewardKind = 'Currency' | 'Furni' | 'Badge' | 'Effect';

export interface RewardLine {
    readonly day: number;
    readonly repeat: boolean;
    readonly kind: RewardKind;
    readonly currency: number;
    readonly amount: number;
    readonly furniId: number;
    readonly furniName: string;
    readonly furniClientId: number;
    readonly wallFurni: boolean;
    readonly badge: string;
    readonly effectId: number;
    readonly effectSeconds: number;
}

export interface SaveRequest {
    readonly slug: string;
    readonly apiKey: string;
    readonly secret: string;
    readonly popup: PopupMode;
    readonly popupDelaySeconds: number;
    readonly openIn: OpenIn;
    readonly toolbar: boolean;
    readonly graceHours: number;
    readonly bubbleAlert: boolean;
    readonly rewards: readonly RewardLine[];
}

export interface ServerInfo {
    readonly name: string;
    readonly slug: string;
    readonly status: string;
    readonly rank: number;
    readonly votesToday: number;
    readonly votesThisMonth: number;
}

export interface SetupAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly setup: SetupView | null;
}

export interface SetupRequest {}

export interface SetupView {
    readonly slug: string;
    readonly apiKey: string;
    readonly secret: string;
    readonly popup: PopupMode;
    readonly popupDelaySeconds: number;
    readonly openIn: OpenIn;
    readonly toolbar: boolean;
    readonly graceHours: number;
    readonly bubbleAlert: boolean;
    readonly rewards: readonly RewardLine[];
}

export interface SnoozeMessage {}

export interface StateMessage {
    readonly configured: boolean;
    readonly canVote: boolean;
    readonly nextVoteAt: string;
    readonly streak: number;
    readonly bestStreak: number;
    readonly nextDay: number;
    readonly today: readonly RewardLine[];
    readonly milestones: readonly MilestoneView[];
    readonly popup: boolean;
    readonly popupDelaySeconds: number;
    readonly openIn: OpenIn;
    readonly toolbar: boolean;
    readonly hotelName: string;
    readonly collect: boolean;
    readonly session: string;
}

export interface TestAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly message: string;
    readonly server: ServerInfo | null;
}

export interface TestRequest {
    readonly apiKey: string;
    readonly slug?: string;
}

export interface VerifyAnswer {
    readonly token: string;
    readonly outcome: VoteOutcome;
    readonly rewards: readonly RewardLine[];
    readonly bonus: readonly RewardLine[];
    readonly streak: number;
    readonly nextVoteAt: string;
    readonly test?: boolean;
}

export interface VerifyMessage {
    readonly token: string;
}

export type VoteOutcome = 'Granted' | 'Pending' | 'Rejected' | 'AlreadyUsed' | 'SharedConnection' | 'SetupNeedsCheck' | 'StaffCheck' | 'AlreadyRewarded' | 'Expired' | 'Invalid' | 'WrongServer' | 'NotConfigured' | 'Unreachable' | 'RateLimited' | 'SlowDown';

export type WindowView = 'Vote' | 'Setup';

export const messages = defineMessages({
    open: toClient<OpenMessage>('habboretros.open'),
    state: toClient<StateMessage>('habboretros.state'),
    verified: toClient<VerifyAnswer>('habboretros.verified'),
    snooze: fromClient<SnoozeMessage>('habboretros.snooze'),
    verify: fromClient<VerifyMessage>('habboretros.verify'),
    link: request<LinkRequest, LinkAnswer>('habboretros.link'),
    save: request<SaveRequest, SetupAnswer>('habboretros.save'),
    setup: request<SetupRequest, SetupAnswer>('habboretros.setup'),
    test: request<TestRequest, TestAnswer>('habboretros.test')
});
