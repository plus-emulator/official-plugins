// The messages that the server part of the array inspector will handle. The client part has no server part yet, so Volt
// rejects each request and the window shows its empty state. With the server part, its build writes messages.gen.ts
// with the same names and types, and that file replaces this one.
import { defineMessages, request } from 'volt-plugin-sdk';

export type Holder = 'Furni' | 'User' | 'Global' | 'Context';

export interface PageRequest {
    readonly holder: Holder;
    readonly variable: number;
    readonly owner: number;
    readonly page: number;
}

export interface ArrayField {
    readonly id: number;
    readonly name: string;
}

export interface ArrayEntry {
    readonly index: number;
    readonly filled: boolean;
    readonly values: readonly string[];
}

export interface ArrayPage {
    readonly found: boolean;
    readonly writable: boolean;
    readonly fields: readonly ArrayField[];
    readonly length: number;
    readonly filled: number;
    readonly page: number;
    readonly pages: number;
    readonly entries: readonly ArrayEntry[];
}

export interface SetValue {
    readonly holder: Holder;
    readonly variable: number;
    readonly owner: number;
    readonly index: number;
    readonly field: number;
    readonly value: string;
}

export interface SetAnswer {
    readonly result: SetResult;
}

export type SetResult = 'Done' | 'NotWritable' | 'NotFound' | 'BadValue';

export const messages = defineMessages({
    page: request<PageRequest, ArrayPage>('arrayinspector.page'),
    set: request<SetValue, SetAnswer>('arrayinspector.set')
});
