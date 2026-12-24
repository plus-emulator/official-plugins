import { definePlugin, type PluginTimer, type ToolbarItemHandle } from 'volt-plugin-sdk';
import { messages, type StateMessage, type VoteOutcome } from './messages.gen';
import { SetupWindow } from './SetupWindow';
import { attemptChannel, forgetAttempt, isVoteMessage, RECEIVED_MESSAGE, removeOldTokens, startAttempt, type View } from './vote';
import { VoteWindow } from './VoteWindow';
import './style.css';

const MAIN = 'habboretros.main';
const SETUP = 'habboretros.setup';
/** HabboRetros gets 3 seconds, and the check may wait for other work of the server part first. */
const CHECK_WAIT_MS = 15_000;
/** A signed vote link works for 10 minutes. A frame never keeps one longer than this, so a vote always carries the player's name. */
const LINK_LIFE_MS = 8 * 60_000;
/** Outcomes after which the same token may still work, so "Try again" checks it again. */
const RETRY_OUTCOMES: readonly VoteOutcome[] = ['Unreachable', 'RateLimited', 'SlowDown'];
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
        /** "Don't remind me this session". It lives in memory only, so a reload or a new login ends it. */
        let snoozed = false;
        let session: string | null = null;
        let button: ToolbarItemHandle | null = null;
        let comeBack: PluginTimer | null = null;
        let popup: PluginTimer | null = null;

        /** The frame of the vote window and the tab of a vote in a new tab. A token counts only from one of these two. */
        const voteFrame: { current: HTMLIFrameElement | null } = { current: null };
        let voteTab: { window: Window; channel: BroadcastChannel | null; player: number | undefined } | null = null;
        let linkAge: PluginTimer | null = null;
        /** The last token, so "Try again" can check it again when HabboRetros did not answer. */
        let lastVote: { token: string; player: number | undefined } | null = null;

        /** Volt can log in as another player before the state of that login comes, so each vote keeps the player who started it. */
        const playerId = () => volt.state.player.get()?.userId;
        const isPlayer = (id: number | undefined) => id !== undefined && id === playerId();

        removeOldTokens();

        const endVoteTab = () => {
            voteTab?.channel?.close();
            voteTab = null;
            forgetAttempt();
        };

        const syncToolbar = () => {
            const current = state.get();
            const wanted = !!current && current.configured && current.toolbar && (current.canVote || current.collect) && !snoozed;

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

                if (now && !now.canVote && new Date(now.nextVoteAt).getTime() <= Date.now()) state.set({ ...now, canVote: true, collect: false, popup: false });
                syncToolbar();
            });
        };

        const openVote = (asPreview = false) => {
            preview.set(asPreview);

            const shown = view.get();
            const keep = shown.kind === 'checking' || (shown.kind === 'frame' && volt.windows.isOpen(MAIN) && Date.now() - shown.at < LINK_LIFE_MS);

            if (!keep) view.set({ kind: 'main' });
            volt.windows.open(MAIN);
        };

        /** The check that waits for its answer. The server part answers with a message, so the client part sets its own time limit. */
        let checking: { token: string; timer: PluginTimer } | null = null;

        const verify = (token: string) => {
            lastVote = { token, player: playerId() };
            checking?.timer.cancel();
            view.set({ kind: 'checking' });
            volt.windows.open(MAIN);

            // The token stays in lastVote, so "Try again" can send it again.
            const timer = volt.timers.after(CHECK_WAIT_MS, () => {
                checking = null;
                view.set({ kind: 'problem', code: 'no_answer' });
            });

            checking = { token, timer };

            try {
                volt.messages.send(messages.verify, { token });
            } catch {
                timer.cancel();
                checking = null;
                view.set({ kind: 'problem', code: 'no_answer' });
            }
        };

        volt.messages.on(messages.verified, (answer) => {
            // An answer that comes after the wait ended still counts, as long as no other token was sent since.
            if (answer.token !== (checking?.token ?? lastVote?.token)) return;

            checking?.timer.cancel();
            checking = null;
            if (!RETRY_OUTCOMES.includes(answer.outcome)) lastVote = null;
            view.set({ kind: 'result', answer });
            if (answer.outcome === 'Granted') volt.sounds.play('credits');
        });

        /** Volt can log in again, also as another player, without a new start of this part. Nothing of the session before stays. */
        const startSession = (id: string) => {
            if (session !== null) {
                volt.windows.close(MAIN);
                volt.windows.close(SETUP);
            }

            session = id;
            snoozed = false;
            lastVote = null;
            checking?.timer.cancel();
            checking = null;
            popup?.cancel();
            linkAge?.cancel();
            endVoteTab();
            voteFrame.current = null;
            preview.set(false);
            view.set({ kind: 'main' });
        };

        volt.messages.on(messages.state, (next) => {
            if (next.session !== session) startSession(next.session);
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

        /** Takes the token of a vote of this player and tells the return page that it came. False when this client does not take it now. */
        const takeToken = (data: unknown, player: number | undefined, reply: (message: { type: string }) => void) => {
            if (!isPlayer(player) || !isVoteMessage(data) || view.get().kind === 'checking') return false;

            reply({ type: RECEIVED_MESSAGE });
            verify(data.token);

            return true;
        };

        // The return page sends the token to the window that holds it: the frame of the vote window, or the hotel tab that opened the vote tab.
        const onMessage = (event: MessageEvent) => {
            if (event.origin !== window.location.origin) return;

            const fromFrame = !!voteFrame.current && event.source === voteFrame.current.contentWindow;
            const fromTab = !!voteTab && event.source === voteTab.window;

            if (!fromFrame && !fromTab) return;

            const source = event.source as Window;
            const shown = view.get();
            const player = fromTab ? voteTab?.player : shown.kind === 'frame' ? shown.player : undefined;

            if (takeToken(event.data, player, (message) => source.postMessage(message, window.location.origin)) && fromTab) endVoteTab();
        };

        window.addEventListener('message', onMessage);
        removeListeners = () => {
            window.removeEventListener('message', onMessage);
            endVoteTab();
        };

        /** The fresh vote link, or null after an error or when another session started since. */
        const askForLink = async () => {
            const asked = session;
            const player = playerId();
            const isSame = () => session === asked && isPlayer(player);

            if (player === undefined) {
                view.set({ kind: 'problem', code: 'link_failed' });

                return null;
            }

            try {
                const answer = await volt.messages.request(messages.link, {});

                if (!isSame()) return null;
                if (!answer.ok) view.set({ kind: 'problem', code: answer.error === 'not_configured' ? 'NotConfigured' : 'link_failed' });

                return answer.ok ? { url: answer.url, player } : null;
            } catch {
                if (isSame()) view.set({ kind: 'problem', code: 'link_failed' });

                return null;
            }
        };

        /**
         * A tab must open in the click itself, or the browser blocks it. So the tab opens first and gets its address when the
         * fresh link is there. Its return page hands the token back through its opener, or through the channel of the attempt.
         */
        const voteInTab = async () => {
            const attempt = startAttempt();
            const tab = window.open('about:blank', '_blank');

            view.set({ kind: 'waiting' });
            const link = await askForLink();

            if (!link) {
                tab?.close();

                return;
            }

            if (!tab) {
                view.set({ kind: 'problem', code: 'popup_blocked' });

                return;
            }

            const channel = attemptChannel(attempt);

            if (channel) {
                channel.onmessage = ({ data }) => {
                    if (takeToken(data, link.player, (message) => channel.postMessage(message))) endVoteTab();
                };
            }

            voteTab?.channel?.close();
            voteTab = { window: tab, channel, player: link.player };
            tab.location.href = link.url;
        };

        /** Shows the vote page with a fresh link, and gets a new link before the old one stops working. */
        const voteInFrame = async () => {
            const link = await askForLink();

            if (!link) return;

            const shown = { kind: 'frame', ...link, at: Date.now() } as const;

            view.set(shown);
            linkAge?.cancel();
            linkAge = volt.timers.after(LINK_LIFE_MS, () => {
                if (view.get() !== shown) return;
                if (volt.windows.isOpen(MAIN)) void voteInFrame();
                else view.set({ kind: 'main' });
            });
        };

        const actions = {
            voteNow: async () => {
                if (state.get()?.openIn === 'Tab') {
                    await voteInTab();

                    return;
                }

                await voteInFrame();
            },
            closed: () => {
                const shown = view.get().kind;

                if (shown === 'frame' || shown === 'waiting') view.set({ kind: 'main' });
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
            retry: () => (lastVote && isPlayer(lastVote.player) ? verify(lastVote.token) : view.set({ kind: 'main' })),
            openInBrowser: voteInTab,
            close: () => {
                volt.windows.close(MAIN);
                view.set({ kind: 'main' });
            }
        };

        volt.windows.register(MAIN, () => <VoteWindow volt={volt} state={state} view={view} preview={preview} actions={actions} frame={voteFrame} />);
        volt.windows.register(SETUP, () => (
            <SetupWindow volt={volt} onPreview={() => openVote(true)} onTestVote={(data, reply) => void takeToken(data, playerId(), reply)} />
        ));
    },

    deactivate() {
        removeListeners?.();
    }
});
