import { definePlugin } from 'volt-plugin-sdk';
import { messages, type StateMessage } from './messages.gen';
import { readState } from './read';

export default definePlugin({
    activate(volt) {
        const state = volt.store<StateMessage | null>(null);

        volt.messages.on(messages.state, (body) => {
            const next = readState(body);

            if (next) state.set(next);
        });
    }
});
