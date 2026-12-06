// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, request, toClient } from 'volt-plugin-sdk';

export interface BuildResult {
    readonly ok: boolean;
    readonly error?: string;
    readonly done?: number;
    readonly failed?: number;
}

export interface ClearRequest {}

export interface CopyRequest {
    readonly direction: Direction;
}

export type Direction = 'North' | 'East' | 'South' | 'West';

export type Grow = 'Area' | 'SameKind';

export interface GrowRequest {
    readonly how: Grow;
}

export interface HeightRequest {
    readonly height: number;
}

export interface MoveRequest {
    readonly direction: Direction;
}

export interface PickUpRequest {}

export interface RaiseRequest {
    readonly by: number;
}

export interface RedoRequest {}

export interface RotateRequest {
    readonly rotation: number;
}

export interface SelectAreaRequest {
    readonly x: number;
    readonly y: number;
    readonly width: number;
    readonly length: number;
}

export interface SelectRequest {
    readonly furni: number;
}

export interface SelectionMessage {
    readonly count: number;
    readonly limit: number;
    readonly canUndo: boolean;
    readonly canRedo: boolean;
    readonly furni: readonly number[];
}

export interface StateRequest {
    readonly state: number;
}

export interface UndoRequest {}

export const messages = defineMessages({
    selection: toClient<SelectionMessage>('buildtool.selection'),
    clear: request<ClearRequest, BuildResult>('buildtool.clear'),
    copy: request<CopyRequest, BuildResult>('buildtool.copy'),
    grow: request<GrowRequest, BuildResult>('buildtool.grow'),
    height: request<HeightRequest, BuildResult>('buildtool.height'),
    move: request<MoveRequest, BuildResult>('buildtool.move'),
    pickUp: request<PickUpRequest, BuildResult>('buildtool.pick_up'),
    raise: request<RaiseRequest, BuildResult>('buildtool.raise'),
    redo: request<RedoRequest, BuildResult>('buildtool.redo'),
    rotate: request<RotateRequest, BuildResult>('buildtool.rotate'),
    select: request<SelectRequest, BuildResult>('buildtool.select'),
    selectArea: request<SelectAreaRequest, BuildResult>('buildtool.select_area'),
    state: request<StateRequest, BuildResult>('buildtool.state'),
    undo: request<UndoRequest, BuildResult>('buildtool.undo')
});
