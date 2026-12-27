// Generated from server-part/messages.json by volt-plugin-sdk. Do not edit: build the server part, then this part.
import { defineMessages, fromClient, request } from 'volt-plugin-sdk';

export interface AddRequest {
    readonly name: string;
}

export interface BarAnswer {
    readonly error: string;
    readonly profiles: readonly ProfileView[];
    readonly active: number;
    readonly mostProfiles: number;
    readonly longestName: number;
}

export interface ClearSlotRequest {
    readonly profileId: number;
    readonly slot: number;
}

export interface OpenRequest {
    readonly firstName: string;
}

export interface ProfileView {
    readonly id: number;
    readonly name: string;
    readonly slots: readonly SlotView[];
}

export interface RemoveRequest {
    readonly profileId: number;
}

export interface RenameRequest {
    readonly profileId: number;
    readonly name: string;
}

export interface SelectRequest {
    readonly profileId: number;
}

export interface SetSlotRequest {
    readonly profileId: number;
    readonly furni: SlotView;
}

export interface SlotView {
    readonly slot: number;
    readonly offerId: number;
    readonly typeId: number;
    readonly wall: boolean;
    readonly param: string;
    readonly direction: number;
    readonly state: number;
}

export interface UseMessage {
    readonly typeId: number;
    readonly hasHeight: boolean;
    readonly height: number;
    readonly state: number;
}

export const messages = defineMessages({
    use: fromClient<UseMessage>('buildbar.use'),
    add: request<AddRequest, BarAnswer>('buildbar.add'),
    clearSlot: request<ClearSlotRequest, BarAnswer>('buildbar.clear_slot'),
    open: request<OpenRequest, BarAnswer>('buildbar.open'),
    remove: request<RemoveRequest, BarAnswer>('buildbar.remove'),
    rename: request<RenameRequest, BarAnswer>('buildbar.rename'),
    select: request<SelectRequest, BarAnswer>('buildbar.select'),
    setSlot: request<SetSlotRequest, BarAnswer>('buildbar.set_slot')
});
