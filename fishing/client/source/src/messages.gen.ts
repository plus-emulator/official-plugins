// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, fromClient, request, toClient } from 'volt-plugin-sdk';

export interface AnglerMessage {
    readonly player: number;
    readonly phase: AnglerPhase;
    readonly fishId: number;
    readonly grams: number;
}

export type AnglerPhase = 'None' | 'Waiting' | 'Fighting' | 'Caught' | 'Escaped';

export interface BucketMessage {
    readonly rows: readonly BucketRow[];
}

export interface BucketRow {
    readonly fishId: number;
    readonly count: number;
    readonly bestGrams: number;
    readonly caught: number;
}

export interface CastAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly cast: number;
    readonly biteInMs: number;
    readonly strikeMs: number;
    readonly waterX: number;
    readonly waterY: number;
}

export interface CastRequest {}

export interface CatchView {
    readonly fishId: number;
    readonly grams: number;
    readonly newSpecies: boolean;
    readonly record: boolean;
}

export interface FightView {
    readonly cast: number;
    readonly rarity: Rarity;
    readonly shape: FishShape;
    readonly difficulty: number;
    readonly seed: number;
    readonly fillMs: number;
    readonly escapeMs: number;
    readonly zone: number;
    readonly image: string;
}

export interface FishList {
    readonly fish: readonly FishView[];
}

export type FishPattern = 'Plain' | 'Stripes' | 'Spots' | 'Scales' | 'Glow';

export type FishShape = 'Slim' | 'Round' | 'Long' | 'Eel' | 'Flat';

export interface FishView {
    readonly id: number;
    readonly name: string;
    readonly rarity: Rarity;
    readonly shape: FishShape;
    readonly pattern: FishPattern;
    readonly colors: string;
    readonly image: string;
    readonly minGrams: number;
    readonly maxGrams: number;
    readonly difficulty: number;
    readonly price: Price;
    readonly catchable: boolean;
}

export interface LandAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly catch: CatchView;
}

export interface LandRequest {
    readonly cast: number;
    readonly caught: boolean;
}

export interface Price {
    readonly currency: number;
    readonly amount: number;
}

export type Rarity = 'Common' | 'Uncommon' | 'Rare' | 'Epic' | 'Legendary';

export interface ReelMessage {}

export interface SellAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly sold: number;
    readonly paid: readonly Price[];
}

export interface SellRequest {
    readonly fishId: number;
}

export interface SpotMessage {
    readonly near: boolean;
    readonly rodOut: boolean;
}

export interface StrikeAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly fight: FightView;
}

export interface StrikeRequest {
    readonly cast: number;
}

export const messages = defineMessages({
    angler: toClient<AnglerMessage>('fishing.angler'),
    bucket: toClient<BucketMessage>('fishing.bucket'),
    fish: toClient<FishList>('fishing.fish'),
    spot: toClient<SpotMessage>('fishing.spot'),
    reel: fromClient<ReelMessage>('fishing.reel'),
    cast: request<CastRequest, CastAnswer>('fishing.cast'),
    land: request<LandRequest, LandAnswer>('fishing.land'),
    sell: request<SellRequest, SellAnswer>('fishing.sell'),
    strike: request<StrikeRequest, StrikeAnswer>('fishing.strike')
});
