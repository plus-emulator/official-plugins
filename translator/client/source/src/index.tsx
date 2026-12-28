import { definePlugin } from 'volt-plugin-sdk';
import { createChatLines } from './chatLines';
import { messages, type StateMessage } from './messages.gen';
import { readLine, readState } from './read';

export default definePlugin({
    activate(volt) {
        const state = volt.store<StateMessage | null>(null);
        const chatLines = createChatLines(volt);

        volt.messages.on(messages.state, (body) => {
            const next = readState(body);

            if (!next) return;

            state.set(next);
            chatLines.setOn(next.chat && (next.mode === 'Chat' || next.mode === 'Both'));
        });

        volt.messages.on(messages.line, (body) => {
            const line = readLine(body);

            if (line) chatLines.translate(line);
        });
    }
});
