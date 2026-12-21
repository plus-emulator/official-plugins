// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, request } from 'volt-plugin-sdk';

export interface DeleteAnswer {
    readonly ok: boolean;
    readonly error: string;
    readonly deleted: number;
}

export interface DeleteRequest {
    readonly furni: readonly number[];
}

export const messages = defineMessages({
    delete: request<DeleteRequest, DeleteAnswer>('deleteitem.delete')
});
