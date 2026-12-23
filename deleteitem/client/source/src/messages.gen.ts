// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, request, toClient } from 'volt-plugin-sdk';

export interface AccessMessage {
    readonly allowed: boolean;
}

export interface DeleteAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly deleted: number;
}

export interface DeleteRequest {
    readonly furni: readonly number[];
}

export const messages = defineMessages({
    access: toClient<AccessMessage>('deleteitem.access'),
    delete: request<DeleteRequest, DeleteAnswer>('deleteitem.delete')
});
