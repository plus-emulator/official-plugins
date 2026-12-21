import { definePlugin, type PluginTimer, type ToolbarItemHandle } from 'volt-plugin-sdk';
import { messages, type StateMessage } from './messages.gen';
import { SetupWindow } from './SetupWindow';
import { CHANNEL, isVoteMessage, RECEIVED_MESSAGE, type View } from './vote';
import { VoteWindow } from './VoteWindow';
import './style.css';

const MAIN = 'habboretros.main';
const SETUP = 'habboretros.setup';
let removeListeners: (() => void) | null = null;

/**
 * The client part of the HabboRetros votes. The server part signs the vote link, checks the vote token with HabboRetros and
 * pays the rewards; this part shows the window, the toolbar icon and the popup, and brings the token back from the vote page.
 */
export default definePlugin({
    activate(volt) {
        const state = volt.store<StateMessage | null>(null);
        const view = volt.store<View>({ kind: 'main' });
        const preview = volt.store(false);
        /** "Don't remind me this session". It lives in memory only, so a reload ends it. */
        let snoozed = false;
        let button: ToolbarItemHandle | null = null;
        let comeBack: PluginTimer | null = null;
        let popup: PluginTimer | null = null;

        const syncToolbar = () => {
            const current = state.get();
            const wanted = !!current && current.configured && current.toolbar && current.canVote && !snoozed;

            if (wanted && !button) {
                button = volt.toolbar.add({ id: 'habboretros.button', icon: volt.asset('img/icon.png'), label: 'habboretros.toolbar', order: 30, onClick: () => openVote() });
                button.setBadge(1);
            } else if (!wanted && button) {
                button.remove();
                button = null;
            }
        };

        /** When the next vote time passes during this session, the player can vote again without a new message of the server. */
        const planComeBack = () => {
            comeBack?.cancel();
            comeBack = null;
            const current = state.get();

            if (!current || current.canVote || !current.configured) return;

            const wait = new Date(current.nextVoteAt).getTime() - Date.now();

            comeBack = volt.timers.after(Math.max(1_000, Math.min(wait + 1_000, 2 ** 31 - 1)), () => {
                const now = state.get();

                if (now && !now.canVote && new Date(now.nextVoteAt).getTime() <= Date.now()) state.set({ ...now, canVote: true, popup: false });
                syncToolbar();
            });
        };

        const openVote = (asPreview = false) => {
            preview.set(asPreview);

            if (view.get().kind !== 'frame' && view.get().kind !== 'checking') view.set({ kind: 'main' });
            volt.windows.open(MAIN);
        };

        volt.messages.on(messages.state, (next) => {
            state.set(next);
            syncToolbar();
            planComeBack();

            if (next.popup && !snoozed) {
                popup?.cancel();
                popup = volt.timers.after(next.popupDelaySeconds * 1_000, () => {
                    const now = state.get();

                    if (now?.canVote && !snoozed && !volt.windows.isOpen(MAIN)) openVote();
                });
            }
        });

        volt.messages.on(messages.open, ({ view: which }) => (which === 'Setup' ? volt.windows.open(SETUP) : openVote()));

        const verify = async (token: string) => {
            view.set({ kind: 'checking' });
            volt.windows.open(MAIN);

            try {
                const answer = await volt.messages.request(messages.verify, { token });

                view.set({ kind: 'result', answer });
                if (answer.outcome === 'Granted') volt.sounds.play('credits');
            } catch {
                view.set({ kind: 'problem', code: 'no_answer' });
            }
        };

        const isWaitingForToken = () => view.get().kind === 'frame' || view.get().kind === 'waiting';

        // The vote page sends the token back from the frame of the window. Only a message of this page, of the hotel's own address, counts.
        const onFrameMessage = (event: MessageEvent) => {
            if (event.origin !== window.location.origin || !isVoteMessage(event.data) || !isWaitingForToken()) return;

            (event.source as Window | null)?.postMessage({ type: RECEIVED_MESSAGE }, window.location.origin);
            void verify(event.data.token);
        };

        // In a tab of its own, the vote page reaches this client over a channel of the same address.
        const channel = typeof BroadcastChannel === 'function' ? new BroadcastChannel(CHANNEL) : null;
        const onChannelMessage = (event: MessageEvent) => {
            if (!isVoteMessage(event.data) || !isWaitingForToken()) return;

            channel?.postMessage({ type: RECEIVED_MESSAGE });
            void verify(event.data.token);
        };

        window.addEventListener('message', onFrameMessage);
        channel?.addEventListener('message', onChannelMessage);
        removeListeners = () => {
            window.removeEventListener('message', onFrameMessage);
            channel?.close();
        };

        const askForLink = async () => {
            try {
                const answer = await volt.messages.request(messages.link, {});

                if (!answer.ok) view.set({ kind: 'problem', code: answer.error === 'not_configured' ? 'NotConfigured' : 'link_failed' });

                return answer.ok ? answer.url : null;
            } catch {
                view.set({ kind: 'problem', code: 'no_answer' });

                return null;
            }
        };

        /**
         * A tab must open in the click itself, or the browser blocks it. So the tab opens first and gets its address when the
         * fresh link is there. The empty tab has the hotel's address, so the hotel can cut its way back to this page first.
         */
        const voteInTab = async () => {
            const tab = window.open('about:blank', '_blank');

            view.set({ kind: 'waiting' });
            const url = await askForLink();

            if (!url) {
                tab?.close();

                return;
            }

            if (!tab) {
                view.set({ kind: 'problem', code: 'popup_blocked' });

                return;
            }

            tab.opener = null;
            tab.location.href = url;
        };

        const actions = {
            voteNow: async () => {
                if (state.get()?.openIn === 'Tab') {
                    await voteInTab();

                    return;
                }

                const url = await askForLink();

                if (url) view.set({ kind: 'frame', url });
            },
            later: () => volt.windows.close(MAIN),
            snooze: () => {
                snoozed = true;
                popup?.cancel();
                volt.messages.send(messages.snooze, {});
                volt.windows.close(MAIN);
                syncToolbar();
            },
            back: () => view.set({ kind: 'main' }),
            openInBrowser: voteInTab,
            close: () => {
                volt.windows.close(MAIN);
                view.set({ kind: 'main' });
            }
        };

        volt.windows.register(MAIN, () => <VoteWindow volt={volt} state={state} view={view} preview={preview} actions={actions} />);
        volt.windows.register(SETUP, () => <SetupWindow volt={volt} onPreview={() => openVote(true)} />);
    },

    deactivate() {
        removeListeners?.();
    }
});
