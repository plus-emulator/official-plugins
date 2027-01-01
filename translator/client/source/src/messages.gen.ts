// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, fromClient, toClient } from 'volt-plugin-sdk';

export type ChatKind = 'Talk' | 'Shout' | 'Whisper';

export interface LineMessage {
    readonly sender: number;
    readonly room: number;
    readonly kind: ChatKind;
    readonly text: string;
    readonly translation: string;
    readonly from: string;
}

export interface PickMessage {
    readonly language: string;
    readonly chat: boolean;
}

export interface StateMessage {
    readonly mode: TranslatorMode;
    readonly languages: readonly string[];
    readonly language: string;
    readonly chat: boolean;
    readonly hotelLanguage: string;
    readonly picked: boolean;
    readonly textsPerMinute: number;
}

export interface TextAnswer {
    readonly hash: string;
    readonly text: string;
}

export interface TextsAskMessage {
    readonly hashes: readonly string[];
}

export interface TextsMessage {
    readonly hotelLanguage: string;
    readonly language: string;
    readonly texts: readonly TextAnswer[];
}

export type TranslatorMode = 'Off' | 'Chat' | 'Ui' | 'Both';

export const messages = defineMessages({
    line: toClient<LineMessage>('translator.line'),
    state: toClient<StateMessage>('translator.state'),
    texts: toClient<TextsMessage>('translator.texts'),
    pick: fromClient<PickMessage>('translator.pick'),
    textsAsk: fromClient<TextsAskMessage>('translator.texts.ask')
});
