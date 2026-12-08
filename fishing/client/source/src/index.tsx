import { definePlugin, Window } from 'volt-plugin-sdk';
import { GetCommunication, RoomUnitLookComposer } from 'volt-plugin-sdk/renderer';
import { setAssetResolver } from './furni';
import { BucketContent } from './BucketWindow';
import { AimLayer, nudge } from './Fight';
import { type BucketRow, type FishView, messages, type SpotMessage } from './messages.gen';
import { Overhead } from './Overhead';
import { Prompt } from './Prompt';
import type { AnglerSeen, Session } from './session';
import './style.css';

/** How long the room sees a landed fish or a splash above the head of the player. */
const SHOW_CATCH_MS = 4500;
const SHOW_ESCAPE_MS = 2500;
const SHOW_MISS_MS = 2600;

let removeKeys = () => {};

/** The client part of fishing. The server part decides where a player can fish, which fish bites and what the player gets. */
export default definePlugin({
    activate(volt) {
        setAssetResolver((path) => volt.asset(path));

        const fish = volt.store<readonly FishView[]>([]);
        const rows = volt.store<readonly BucketRow[]>([]);
        const spot = volt.store<SpotMessage>({ near: false, rodOut: false });
        const session = volt.store<Session>({ phase: 'idle' });
        const anglers = volt.store<ReadonlyMap<number, AnglerSeen>>(new Map());
        /** The fish id of a sale that waits for the server, 0 for "sell all". */
        const selling = volt.store<number | null>(null);
        let ticket = 0;

        const play = (file: string) => volt.sounds.playFile(`sounds/${file}.wav`);

        /** A cast that ends before a fight shows its reason for a moment, then the cast button comes back. */
        const miss = (reason: string) => {
            const mine = ++ticket;

            session.set({ phase: 'missed', reason });
            volt.timers.after(SHOW_MISS_MS, () => {
                if (ticket === mine && session.get().phase === 'missed') session.set({ phase: 'idle' });
            });
        };

        const errorText = (code: string) => {
            const key = `fishing.error.${code}`;

            return volt.text(key) === key ? 'fishing.error.other' : key;
        };

        const cast = async () => {
            const now = session.get().phase;

            if (now !== 'idle' && now !== 'missed' && now !== 'caught') return;

            const asked = ++ticket;
            session.set({ phase: 'casting' });

            try {
                const answer = await volt.messages.request(messages.cast, {});

                if (ticket !== asked) return;
                if (!answer.ok) return miss(errorText(answer.error));

                GetCommunication().connection.send(new RoomUnitLookComposer(answer.waterX, answer.waterY));
                play('cast');
                const mine = ++ticket;
                const biteAt = performance.now() + answer.biteInMs;

                session.set({ phase: 'waiting', cast: answer.cast, biteAt, strikeMs: answer.strikeMs });
                volt.timers.after(answer.biteInMs, () => {
                    const current = session.get();

                    if (ticket !== mine || current.phase !== 'waiting') return;

                    play('bite');
                    session.set({ phase: 'bite', cast: current.cast, until: performance.now() + current.strikeMs, strikeMs: current.strikeMs });
                    volt.timers.after(current.strikeMs + 300, () => {
                        const later = session.get();

                        if (ticket === mine && later.phase === 'bite') miss('fishing.missed.late');
                    });
                });
            } catch {
                if (ticket === asked) miss('fishing.error.no_answer');
            }
        };

        const strike = async () => {
            const current = session.get();

            if (current.phase !== 'bite' && current.phase !== 'waiting') return;

            const cast = current.cast;
            const asked = ++ticket;
            session.set({ phase: 'striking', cast });

            try {
                const answer = await volt.messages.request(messages.strike, { cast });

                if (ticket !== asked) return;
                if (!answer.ok) return miss(answer.error === 'too_early' ? 'fishing.missed.early' : answer.error === 'too_late' ? 'fishing.missed.late' : errorText(answer.error));

                play('strike');
                session.set({ phase: 'fight', cast, fight: answer.fight });
            } catch {
                if (ticket === asked) miss('fishing.error.no_answer');
            }
        };

        const land = async (cast: number, caught: boolean) => {
            const current = session.get();

            if (current.phase !== 'fight' || current.cast !== cast) return;

            const asked = ticket;
            session.set({ phase: 'landing', cast, fight: current.fight, caught });

            try {
                const answer = await volt.messages.request(messages.land, { cast, caught });

                if (ticket !== asked) return;
                if (answer.ok && answer.catch.fishId > 0) {
                    const mine = ++ticket;
                    const landed = fish.get().find((one) => one.id === answer.catch.fishId);

                    play('catch');
                    session.set({ phase: 'caught', catch: answer.catch });
                    volt.timers.after(SHOW_CATCH_MS, () => {
                        if (ticket === mine && session.get().phase === 'caught') session.set({ phase: 'idle' });
                    });

                    if (landed) {
                        volt.notifications.bubble({
                            message: volt.text('fishing.caught_bubble', { name: landed.name }),
                            image: volt.asset('img/icon.png'),
                            link: 'fishing/bucket'
                        });
                    }
                } else {
                    play('escape');
                    miss('fishing.missed.escaped');
                }
            } catch {
                if (ticket === asked) miss('fishing.missed.escaped');
            }
        };

        const letGo = () => {
            const current = session.get();

            if (current.phase === 'fight') void land(current.cast, false);
        };

        const reelIn = () => {
            if (session.get().phase !== 'waiting') return;

            ticket++;
            volt.messages.send(messages.reel, {});
            session.set({ phase: 'idle' });
        };

        const sell = async (fishId: number) => {
            if (selling.get() !== null) return;

            const entry = fish.get().find((one) => one.id === fishId);
            const message = fishId === 0 ? volt.text('fishing.sell.all_confirm') : volt.text('fishing.sell.confirm', { name: entry?.name ?? '' });

            selling.set(fishId);

            try {
                if (!(await volt.dialogs.confirm({ title: volt.text('fishing.bucket.title'), message, confirmText: volt.text('fishing.bucket.sell') }))) return;

                const answer = await volt.messages.request(messages.sell, { fishId });

                if (answer.ok) {
                    volt.sounds.play('credits');
                    const paid = answer.paid.map((price) => `${price.amount.toLocaleString()} ${volt.gameData.currency(price.currency).name}`).join(', ');
                    volt.notifications.bubble({ message: volt.text('fishing.sold', { count: answer.sold, paid }), image: volt.asset('img/icon.png'), link: 'fishing/bucket' });
                }

                if (!answer.ok || answer.error) await volt.dialogs.alert({ title: volt.text('fishing.bucket.title'), message: volt.text(errorText(answer.error || 'other')) });
            } catch {
                await volt.dialogs.alert({ title: volt.text('fishing.bucket.title'), message: volt.text('fishing.error.no_answer') });
            } finally {
                selling.set(null);
            }
        };

        volt.messages.on(messages.fish, (body) => fish.set(body.fish));
        volt.messages.on(messages.bucket, (body) => rows.set(body.rows));
        volt.messages.on(messages.spot, (body) => {
            spot.set(body);

            // The server put the rod away: the player walked off or left the room.
            if (!body.rodOut && ['waiting', 'bite', 'striking', 'fight'].includes(session.get().phase)) {
                ticket++;
                session.set({ phase: 'idle' });
            }
        });
        volt.messages.on(messages.angler, (body) => {
            const next = new Map(anglers.get());
            const at = Date.now();

            if (body.phase === 'None') next.delete(body.player);
            else next.set(body.player, { phase: body.phase, fishId: body.fishId, grams: body.grams, at });

            anglers.set(next);

            const fade = body.phase === 'Caught' ? SHOW_CATCH_MS : body.phase === 'Escaped' ? SHOW_ESCAPE_MS : 0;

            if (fade)
                volt.timers.after(fade, () => {
                    const seen = anglers.get().get(body.player);

                    if (seen?.at !== at) return;

                    const later = new Map(anglers.get());
                    later.delete(body.player);
                    anglers.set(later);
                });
        });

        volt.events.on('room.left', () => {
            ticket++;
            anglers.set(new Map());
            spot.set({ near: false, rodOut: false });

            session.set({ phase: 'idle' });
        });

        // Space strikes while the float is under water, also from the chat bar while it holds no text. During the fight the arrow
        // keys move the light and Escape lets the fish go, so the avatar does not walk off the shore. Volt's own room keys
        // listen on the window too, so only stopping the event at once keeps them from walking the avatar.
        const onKey = (event: KeyboardEvent) => {
            const target = event.target;
            const field = target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement ? target : null;
            const typing = (field !== null && field.value.trim() !== '') || (target instanceof HTMLElement && target.isContentEditable);
            const phase = session.get().phase;

            if (typing || event.isComposing || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;

            const take = () => {
                event.preventDefault();
                event.stopImmediatePropagation();
            };

            if (phase === 'bite' && event.code === 'Space') {
                take();
                void strike();
            } else if (phase === 'fight' && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
                take();
                nudge(event.key === 'ArrowLeft' ? -0.06 : 0.06);
            } else if (phase === 'fight' && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) {
                take();
            } else if (phase === 'fight' && event.key === 'Escape') {
                take();
                letGo();
            }
        };

        removeKeys();
        window.addEventListener('keydown', onKey, true);
        removeKeys = () => window.removeEventListener('keydown', onKey, true);

        volt.windows.register('fishing.bucket', () => (
            <Window title={volt.text('fishing.bucket.title')} width={520}>
                <BucketContent volt={volt} fish={fish} rows={rows} busy={selling} sell={(fishId) => void sell(fishId)} />
            </Window>
        ));

        volt.menus.add({
            id: 'fishing.bucket',
            menu: 'me',
            label: 'fishing.bucket.title',
            icon: volt.asset('img/icon.png'),
            onClick: () => volt.windows.toggle('fishing.bucket')
        });

        volt.links.register('fishing/bucket', () => volt.windows.open('fishing.bucket'));

        volt.screen.add({
            id: 'fishing.prompt',
            place: 'chat-field',
            component: () => <Prompt volt={volt} spot={spot} session={session} cast={() => void cast()} strike={() => void strike()} reelIn={reelIn} />
        });

        volt.screen.add({
            id: 'fishing.over',
            place: 'avatar',
            component: ({ target }) => <Overhead volt={volt} target={target} anglers={anglers} fish={fish} session={session} land={(cast, caught) => void land(cast, caught)} />
        });

        volt.screen.add({
            id: 'fishing.aim',
            place: 'room',
            component: () => (session.use().phase === 'fight' ? <AimLayer /> : null)
        });
    },
    deactivate() {
        removeKeys();
    }
});
