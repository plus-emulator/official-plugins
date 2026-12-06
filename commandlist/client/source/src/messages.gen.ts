// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, request } from 'volt-plugin-sdk';

export interface CommandView {
    readonly name: string;
    readonly usage: string;
    readonly description: string;
}

export interface CommandsAnswer {
    readonly commands: readonly CommandView[];
}

export interface CommandsRequest {}

export const messages = defineMessages({
    commands: request<CommandsRequest, CommandsAnswer>('commandlist.commands')
});
