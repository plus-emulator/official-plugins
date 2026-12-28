import { definePlugin } from 'volt-plugin-sdk';
import { createChatLines } from './chatLines';
import { createHotelTexts } from './hotelTexts';
import { messages, type StateMessage } from './messages.gen';
import { readLine, readState, readTexts } from './read';

export default definePlugin({
    activate(volt) {
        const state = volt.store<StateMessage | null>(null);
        const chatLines = createChatLines(volt);
        const hotelTexts = createHotelTexts(volt);

        volt.messages.on(messages.state, (body) => {
            const next = readState(body);

            if (!next) return;

            state.set(next);
            chatLines.setOn(next.chat && (next.mode === 'Chat' || next.mode === 'Both'));
            hotelTexts.setState(next);
        });

        volt.messages.on(messages.line, (body) => {
            const line = readLine(body);

            if (line) chatLines.translate(line);
        });

        volt.messages.on(messages.texts, (body) => {
            const texts = readTexts(body);

            if (texts) hotelTexts.answer(texts);
        });
    }
});
