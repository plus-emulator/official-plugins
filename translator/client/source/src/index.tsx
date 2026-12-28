import { useEffect } from 'react';
import { definePlugin, type PluginHandle, type PluginTimer } from 'volt-plugin-sdk';
import { createChatLines } from './chatLines';
import { createHotelTexts } from './hotelTexts';
import { languageName, offeredLanguage } from './languages';
import { messages, type PickMessage, type StateMessage } from './messages.gen';
import { readLine, readState, readTexts } from './read';
import { Settings } from './Settings';
import { createWords } from './words';
import './style.css';

const PICKED_BY_ITSELF = 'pickedByItself';
const ANSWER_TIME_MS = 3_000;

export default definePlugin({
    activate(volt) {
        const state = volt.store<StateMessage | null>(null);
        /** What the player just picked. It counts until the server part answers with the new state. */
        const picking = volt.store<PickMessage | null>(null);
        const words = createWords(volt);
        const chatLines = createChatLines(volt);
        const hotelTexts = createHotelTexts(volt);
        let pickingTimer: PluginTimer | null = null;
        let toAnnounce = '';
        let tab: PluginHandle | null = null;
        let tabLabel = '';
        let isTabOpen = false;

        const pick = (change: Partial<PickMessage>) => {
            const now = picking.get() ?? state.get();

            if (!now) return;

            const next = { language: now.language, chat: now.chat, ...change };

            picking.set(next);
            pickingTimer?.cancel();
            pickingTimer = volt.timers.after(ANSWER_TIME_MS, () => picking.set(null));
            volt.messages.send(messages.pick, next);
        };

        const pickOnFirstRun = ({ languages, hotelLanguage, picked }: StateMessage) => {
            if (picked || volt.storage.get(PICKED_BY_ITSELF, false)) return;

            const language = offeredLanguage(languages, navigator.languages);

            if (!language || language === hotelLanguage) return;

            volt.storage.set(PICKED_BY_ITSELF, true);
            toAnnounce = language;
            pick({ language });
        };

        /** Volt reads the label of a tab once and closes the window of a removed tab. So a new label waits until the window is closed. */
        const labelTab = () => {
            const label = words.say('translator.title');

            if (isTabOpen || label === tabLabel) return;

            tab?.remove();
            tabLabel = label;
            tab = volt.settings.addTab({ id: 'translator.settings', label, component: SettingsTab });
        };

        const onTabOpen = () => {
            isTabOpen = true;

            return () => {
                isTabOpen = false;
                volt.timers.after(0, labelTab);
            };
        };

        const SettingsTab = () => {
            useEffect(onTabOpen, []);

            return <Settings state={state.use()} picking={picking.use()} say={words.use()} pick={pick} />;
        };

        const announce = ({ language, mode }: StateMessage) =>
            volt.notifications.bubble({
                message: words.say('translator.started', {
                    language: languageName(language, language),
                    // With only chat translated, the menu keeps the word of the hotel.
                    settings: mode === 'Chat' ? volt.text('widget.memenu.settings') : words.say('translator.settings'),
                    title: tabLabel
                })
            });

        volt.messages.on(messages.state, async (body) => {
            const next = readState(body);

            if (!next) return;

            state.set(next);
            picking.set(null);
            chatLines.setOn(next.chat && (next.mode === 'Chat' || next.mode === 'Both'));
            hotelTexts.setState(next);

            if (next.mode === 'Off') return;

            pickOnFirstRun(next);
            await words.setLanguage(next.language === next.hotelLanguage ? '' : next.language);
            labelTab();

            if (toAnnounce === next.language) {
                toAnnounce = '';
                announce(next);
            }
        });

        volt.messages.on(messages.line, (body) => {
            const line = readLine(body);

            if (line) chatLines.translate(line);
        });

        volt.messages.on(messages.texts, (body) => {
            const texts = readTexts(body);

            if (texts) hotelTexts.answer(texts);
        });

        labelTab();
    }
});
