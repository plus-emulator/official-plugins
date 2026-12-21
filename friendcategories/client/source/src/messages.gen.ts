// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, fromClient, request, toClient } from 'volt-plugin-sdk';

export interface AddRequest {
    readonly name: string;
    readonly friend: number;
}

export interface CategoriesAnswer {
    readonly error: string;
    readonly categories: readonly CategoryView[];
    readonly friendCategoryId: number;
    readonly mostCategories: number;
    readonly longestName: number;
}

export interface CategoryView {
    readonly id: number;
    readonly name: string;
}

export interface ListRequest {
    readonly friend: number;
}

export interface MoveRequest {
    readonly friend: number;
    readonly categoryId: number;
}

export interface RemoveRequest {
    readonly categoryId: number;
    readonly friend: number;
}

export interface RenameRequest {
    readonly categoryId: number;
    readonly name: string;
    readonly friend: number;
}

export interface TypeMessage {
    readonly friend: number;
    readonly typing: boolean;
}

export interface TypingMessage {
    readonly friend: number;
    readonly name: string;
    readonly typing: boolean;
}

export const messages = defineMessages({
    typing: toClient<TypingMessage>('friendcategories.typing'),
    type: fromClient<TypeMessage>('friendcategories.type'),
    add: request<AddRequest, CategoriesAnswer>('friendcategories.add'),
    list: request<ListRequest, CategoriesAnswer>('friendcategories.list'),
    move: request<MoveRequest, CategoriesAnswer>('friendcategories.move'),
    remove: request<RemoveRequest, CategoriesAnswer>('friendcategories.remove'),
    rename: request<RenameRequest, CategoriesAnswer>('friendcategories.rename')
});
