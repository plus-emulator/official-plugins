// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, request } from 'volt-plugin-sdk';

export interface LampsAnswer {
    readonly room: number;
    readonly lamps: readonly number[];
    readonly reversedLamps: readonly number[];
    readonly brightness: number;
    readonly reach: number;
    readonly roomDim: number;
}

export interface LampsRequest {}

export const messages = defineMessages({
    lamps: request<LampsRequest, LampsAnswer>('lampglow.lamps')
});
