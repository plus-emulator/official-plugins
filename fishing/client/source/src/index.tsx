import { useEffect } from 'react';
import { definePlugin, Window } from 'volt-plugin-sdk';
import { BucketContent } from './BucketWindow';
import { FightContent } from './Fight';
import { type BucketRow, type FishView, messages, type SpotMessage } from './messages.gen';
import { Overhead } from './Overhead';
import { Prompt } from './Prompt';
import { type AnglerSeen, inWindow, type Session } from './session';
import './style.css';

/** How long the room sees a landed fish or a splash above the head of the player. */
const SHOW_CATCH_MS = 4500;
const SHOW_ESCAPE_MS = 2500;
const SHOW_MISS_MS = 2600;

let removeKeys = () => {};

/** The client part of fishing. The server part decides where a player can fish, which fish bites and what the player gets. */
export default definePlugin({
    activate(volt) {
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

            if (now !== 'idle' && now !== 'missed' && now !== 'caught' && now !== 'escaped') return;

            volt.windows.close('fishing.fight');
            session.set({ phase: 'casting' });

            try {
                const answer = await volt.messages.request(messages.cast, {});

                if (!answer.ok) return miss(errorText(answer.error));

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
                miss('fishing.error.no_answer');
            }
        };

        const strike = async () => {
            const current = session.get();

            if (current.phase !== 'bite' && current.phase !== 'waiting') return;

            const cast = current.cast;
            ticket++;
            session.set({ phase: 'striking', cast });

            try {
                const answer = await volt.messages.request(messages.strike, { cast });

                if (!answer.ok) return miss(answer.error === 'too_early' ? 'fishing.missed.early' : answer.error === 'too_late' ? 'fishing.missed.late' : errorText(answer.error));

                play('strike');
                session.set({ phase: 'fight', cast, fight: answer.fight });
                volt.windows.open('fishing.fight');
            } catch {
                miss('fishing.error.no_answer');
            }
        };

        const land = async (cast: number, caught: boolean) => {
            const current = session.get();

            if (current.phase !== 'fight' || current.cast !== cast) return;

            session.set({ phase: 'landing', cast, fight: current.fight, caught });

            try {
                const answer = await volt.messages.request(messages.land, { cast, caught });

                if (answer.ok && answer.catch.fishId > 0) {
                    play('catch');
                    session.set({ phase: 'caught', catch: answer.catch });
                } else {
                    play('escape');
                    session.set({ phase: 'escaped' });
                }
            } catch {
                session.set({ phase: 'escaped' });
            }
        };

        const reelIn = () => {
            if (session.get().phase !== 'waiting') return;

            ticket++;
            volt.messages.send(messages.reel, {});
            session.set({ phase: 'idle' });
        };

        /** A closed fight window lets the fish go, also when the player closes it with the cross of the frame. */
        const fightClosed = () => {
            const current = session.get();

            if (current.phase === 'fight') void land(current.cast, false);
            else if (current.phase === 'caught' || current.phase === 'escaped') session.set({ phase: 'idle' });
        };
        const closeFight = () => volt.windows.close('fishing.fight');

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
            if (!body.rodOut && (session.get().phase === 'waiting' || session.get().phase === 'bite')) {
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

            if (!inWindow(session.get())) session.set({ phase: 'idle' });
        });

        // Space strikes while the float is under water, unless the player types.
        const onKey = (event: KeyboardEvent) => {
            if (event.code !== 'Space' || session.get().phase !== 'bite') return;

            const target = event.target;

            if (target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement || (target instanceof HTMLElement && target.isContentEditable)) return;

            event.preventDefault();
            void strike();
        };

        window.addEventListener('keydown', onKey);
        removeKeys = () => window.removeEventListener('keydown', onKey);

        volt.windows.register('fishing.fight', () => {
            const current = session.use();

            useEffect(() => fightClosed, []);
            const title = current.phase === 'caught' ? 'fishing.title.caught' : current.phase === 'escaped' ? 'fishing.title.escaped' : 'fishing.title.fight';

            return (
                <Window title={volt.text(title)} width={480}>
                    <FightContent
                        volt={volt}
                        session={session}
                        fish={fish}
                        land={land}
                        castAgain={() => void cast()}
                        openBucket={() => {
                            closeFight();
                            volt.windows.open('fishing.bucket');
                        }}
                        close={closeFight}
                    />
                </Window>
            );
        });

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
            component: ({ target }) => <Overhead volt={volt} target={target} anglers={anglers} fish={fish} />
        });
    },
    deactivate() {
        removeKeys();
    }
});
