import type { VoltPluginApi } from 'volt-plugin-sdk';
import { type BarAnswer, messages, type ProfileView, type SlotView } from './messages.gen';

const NOTHING: BarAnswer = { error: '', profiles: [], active: 0, mostProfiles: 0, longestName: 25 };

/** The build profiles of the player. The server part keeps them; this keeps the last answer. */
export const createProfiles = (volt: VoltPluginApi) => {
    const bar = volt.store<BarAnswer>(NOTHING);
    let asked = 0;

    /** Every answer has all profiles, so an answer to an older question is dropped. */
    const run = async (question: Promise<BarAnswer>): Promise<boolean> => {
        const number = ++asked;

        try {
            const answer = await question;

            if (number === asked) bar.set(answer);
            if (answer.error) volt.notifications.bubble({ message: volt.text(`buildbar.error.${answer.error}`) });

            return !answer.error;
        } catch {
            volt.notifications.bubble({ message: volt.text('buildbar.error.server') });

            return false;
        }
    };

    const active = (from: BarAnswer = bar.get()): ProfileView | null => from.profiles.find((profile) => profile.id === from.active) ?? null;

    const select = (profileId: number) => {
        if (profileId === bar.get().active) return;

        // The slots change at once. The answer of the server part comes later and says the same.
        bar.set({ ...bar.get(), active: profileId });
        void run(volt.messages.request(messages.select, { profileId }));
    };

    return {
        bar,
        active,
        select,
        open: () => run(volt.messages.request(messages.open, { firstName: volt.text('buildbar.first') })),
        add: () => {
            const names = new Set(bar.get().profiles.map((profile) => profile.name.toLowerCase()));
            let number = names.size + 1;

            while (names.has(volt.text('buildbar.next', { number }).toLowerCase())) number++;

            return run(volt.messages.request(messages.add, { name: volt.text('buildbar.next', { number }) }));
        },
        rename: (profileId: number, name: string) => run(volt.messages.request(messages.rename, { profileId, name })),
        remove: async (profile: ProfileView) => {
            const sure = await volt.dialogs.confirm({ title: volt.text('buildbar.title'), message: volt.text('buildbar.delete.ask', { name: profile.name }) });

            if (sure) await run(volt.messages.request(messages.remove, { profileId: profile.id }));
        },
        /** Shows the profile before or after the active one, and goes round at the ends. */
        step: (by: 1 | -1) => {
            const { profiles, active: shown } = bar.get();
            const at = profiles.findIndex((profile) => profile.id === shown);

            if (profiles.length > 1) select(profiles[(at + by + profiles.length) % profiles.length].id);
        },
        put: (profileId: number, furni: SlotView) => run(volt.messages.request(messages.setSlot, { profileId, furni })),
        clear: (profileId: number, slot: number) => run(volt.messages.request(messages.clearSlot, { profileId, slot }))
    };
};

export type Profiles = ReturnType<typeof createProfiles>;
