import { type CSSProperties, type PointerEvent, useEffect, useRef, useState } from 'react';
import { Button, CurrencyIcon } from 'volt-plugin-sdk';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { createFight, type FightState } from './fight';
import { weightText } from './fish';
import { FishArt } from './FishArt';
import type { CatchView, FightView, FishView } from './messages.gen';
import type { Session } from './session';

interface FightWindowProps {
    volt: VoltPluginApi;
    session: PluginStore<Session>;
    fish: PluginStore<readonly FishView[]>;
    land(cast: number, caught: boolean): void;
    castAgain(): void;
    openBucket(): void;
    close(): void;
}

/** The fight, then the fish that came out of the water or the splash of the one that got away. */
export const FightContent = ({ volt, session, fish, land, castAgain, openBucket, close }: FightWindowProps) => {
    const current = session.use();
    const allFish = fish.use();

    if (current.phase === 'fight' || current.phase === 'landing') {
        return <Stage key={current.cast} volt={volt} fight={current.fight} landing={current.phase === 'landing'} onEnd={(caught) => land(current.cast, caught)} />;
    }

    if (current.phase === 'caught') {
        const landed = allFish.find((one) => one.id === current.catch.fishId);

        return landed ? <CatchCard volt={volt} fish={landed} caught={current.catch} castAgain={castAgain} openBucket={openBucket} /> : null;
    }

    if (current.phase === 'escaped') {
        return (
            <div className="fishing-result fishing-result--escaped">
                <div className="fishing-result__splash" aria-hidden="true">
                    {Array.from({ length: 9 }, (_, index) => (
                        <i key={index} style={{ '--i': index } as CSSProperties} />
                    ))}
                </div>
                <div className="fishing-result__title">{volt.text('fishing.escaped.title')}</div>
                <div className="fishing-result__line">{volt.text('fishing.escaped.text')}</div>
                <div className="fishing-result__actions">
                    <Button variant="primary" onClick={castAgain}>
                        {volt.text('fishing.cast_again')}
                    </Button>
                    <Button variant="secondary" onClick={close}>
                        {volt.text('fishing.close')}
                    </Button>
                </div>
            </div>
        );
    }

    return null;
};

const INTRO_MS = 900;

const Stage = ({ volt, fight, landing, onEnd }: { volt: VoltPluginApi; fight: FightView; landing: boolean; onEnd(caught: boolean): void }) => {
    const stage = useRef<HTMLDivElement>(null);
    const fishBox = useRef<HTMLDivElement>(null);
    const zone = useRef<HTMLDivElement>(null);
    const line = useRef<SVGPathElement>(null);
    const reel = useRef<SVGCircleElement>(null);
    const reelText = useRef<HTMLDivElement>(null);
    const strain = useRef<HTMLDivElement>(null);
    const engine = useRef<ReturnType<typeof createFight> | null>(null);
    const ended = useRef(onEnd);
    const [started, setStarted] = useState(false);

    ended.current = onEnd;
    engine.current ??= createFight(fight);

    useEffect(() => {
        const { state, step } = engine.current!;
        let frame = 0;
        let last = performance.now();
        const begin = last + INTRO_MS;
        let keys = 0;
        let begun = false;

        const onKey = (event: KeyboardEvent, down: boolean) => {
            if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
            if (event.target instanceof HTMLInputElement || event.target instanceof HTMLTextAreaElement) return;

            event.preventDefault();
            const bit = event.key === 'ArrowLeft' ? 1 : 2;
            keys = down ? keys | bit : keys & ~bit;
        };
        const down = (event: KeyboardEvent) => onKey(event, true);
        const up = (event: KeyboardEvent) => onKey(event, false);

        window.addEventListener('keydown', down);
        window.addEventListener('keyup', up);

        const draw = (now: number) => {
            const dt = now - last;
            last = now;

            if (now >= begin) {
                if (!begun) {
                    begun = true;
                    setStarted(true);
                }

                if (keys & 1) state.aim = Math.max(0, state.aim - dt / 1100);
                if (keys & 2) state.aim = Math.min(1, state.aim + dt / 1100);

                step(dt);
            }

            paint(state);

            if (state.ended) {
                ended.current(state.ended === 'caught');
                return;
            }

            frame = requestAnimationFrame(draw);
        };

        const paint = (now: FightState) => {
            const box = stage.current;

            if (!box) return;

            const width = box.clientWidth;
            box.dataset.in = String(now.inZone);
            box.dataset.dash = String(now.dashing);
            box.style.setProperty('--fishing-tug', now.tug.toFixed(3));
            box.style.setProperty('--fishing-strain', now.strain.toFixed(3));

            if (fishBox.current) fishBox.current.style.transform = `translateX(${(now.fish * width).toFixed(1)}px) scaleX(${now.facing})`;
            if (zone.current) zone.current.style.transform = `translateX(${(now.zone * width).toFixed(1)}px)`;

            if (line.current) {
                const x = now.zone * width;
                const sag = 18 - now.tug * 16;
                line.current.setAttribute('d', `M 6 0 Q ${((6 + x) / 2).toFixed(1)} ${sag.toFixed(1)} ${x.toFixed(1)} 30`);
            }

            if (reel.current) reel.current.style.strokeDashoffset = String((1 - now.reel) * 100);
            if (reelText.current) reelText.current.textContent = `${Math.floor(now.reel * 100)}%`;
            if (strain.current) strain.current.style.transform = `scaleX(${now.strain.toFixed(3)})`;
        };

        frame = requestAnimationFrame(draw);

        return () => {
            cancelAnimationFrame(frame);
            window.removeEventListener('keydown', down);
            window.removeEventListener('keyup', up);
        };
    }, []);

    const aim = (event: PointerEvent<HTMLDivElement>) => {
        const box = stage.current;

        if (!box || !engine.current) return;

        const rect = box.getBoundingClientRect();
        engine.current.state.aim = Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width));
    };

    return (
        <div className="fishing-fight" data-rarity={fight.rarity}>
            <div className="fishing-fight__top">
                <div className="fishing-chip" data-rarity={fight.rarity}>
                    {volt.text(`fishing.rarity.${fight.rarity.toLowerCase()}`)}
                </div>
                <div className="fishing-fight__stars" title={volt.text('fishing.difficulty', { level: fight.difficulty })}>
                    {Array.from({ length: 5 }, (_, index) => (
                        <i key={index} data-on={index < Math.ceil(fight.difficulty / 2) || undefined} />
                    ))}
                </div>
                <div className="fishing-fight__hint">{volt.text(landing ? 'fishing.fight.landing' : started ? 'fishing.fight.hint' : 'fishing.fight.strike')}</div>
            </div>
            <div
                ref={stage}
                className="fishing-stage"
                style={{ '--fishing-zone': fight.zone } as CSSProperties}
                onPointerMove={aim}
                onPointerDown={(event) => {
                    event.currentTarget.setPointerCapture(event.pointerId);
                    aim(event);
                }}
                data-in="true"
            >
                <div className="fishing-stage__sky" />
                <div className="fishing-stage__water">
                    <div className="fishing-stage__rays" />
                    <div className="fishing-stage__floor" />
                    <div className="fishing-stage__weed fishing-stage__weed--a" />
                    <div className="fishing-stage__weed fishing-stage__weed--b" />
                    <div className="fishing-stage__weed fishing-stage__weed--c" />
                    {Array.from({ length: 7 }, (_, index) => (
                        <i key={index} className="fishing-stage__bubble" style={{ '--i': index } as CSSProperties} />
                    ))}
                </div>
                <div ref={zone} className="fishing-zone">
                    <div className="fishing-zone__beam" />
                    <div className="fishing-zone__ring" />
                </div>
                <div ref={fishBox} className="fishing-shadow">
                    <FishArt fish={{ shape: fight.shape, pattern: 'Plain', colors: '', image: '', name: '' }} size={58} shadow />
                </div>
                <svg className="fishing-line" aria-hidden="true">
                    <path ref={line} d="M 6 0 Q 100 18 200 30" />
                </svg>
                {!started && <div className="fishing-stage__strike">{volt.text('fishing.fight.strike')}</div>}
            </div>
            <div className="fishing-meters">
                <div className="fishing-meter fishing-meter--reel">
                    <svg viewBox="0 0 40 40" aria-hidden="true">
                        <circle className="fishing-meter__groove" cx="20" cy="20" r="15.9" pathLength={100} />
                        <circle ref={reel} className="fishing-meter__fill" cx="20" cy="20" r="15.9" pathLength={100} />
                    </svg>
                    <div className="fishing-meter__value" ref={reelText}>
                        0%
                    </div>
                    <div className="fishing-meter__label">{volt.text('fishing.meter.reel')}</div>
                </div>
                <div className="fishing-meter fishing-meter--strain">
                    <div className="fishing-meter__label">{volt.text('fishing.meter.strain')}</div>
                    <div className="fishing-strain">
                        <div ref={strain} className="fishing-strain__fill" />
                    </div>
                </div>
            </div>
        </div>
    );
};

const CatchCard = ({ volt, fish, caught, castAgain, openBucket }: { volt: VoltPluginApi; fish: FishView; caught: CatchView; castAgain(): void; openBucket(): void }) => (
    <div className="fishing-result fishing-result--caught" data-rarity={fish.rarity}>
        <div className="fishing-result__burst" aria-hidden="true" />
        <div className="fishing-result__fish">
            <FishArt fish={fish} size={192} />
        </div>
        <div className="fishing-result__tags">
            <div className="fishing-chip" data-rarity={fish.rarity}>
                {volt.text(`fishing.rarity.${fish.rarity.toLowerCase()}`)}
            </div>
            {caught.newSpecies && <div className="fishing-tag fishing-tag--new">{volt.text('fishing.new_species')}</div>}
            {caught.record && <div className="fishing-tag fishing-tag--record">{volt.text('fishing.record')}</div>}
        </div>
        <div className="fishing-result__title">{fish.name}</div>
        <div className="fishing-result__facts">
            <div className="fishing-fact">
                <div className="fishing-fact__label">{volt.text('fishing.weight')}</div>
                <div className="fishing-fact__value">{weightText(caught.grams)}</div>
            </div>
            {fish.price.amount > 0 && (
                <div className="fishing-fact">
                    <div className="fishing-fact__label">{volt.text('fishing.worth')}</div>
                    <div className="fishing-fact__value fishing-price">
                        <CurrencyIcon type={fish.price.currency} />
                        <div>{fish.price.amount.toLocaleString()}</div>
                    </div>
                </div>
            )}
        </div>
        <div className="fishing-result__actions">
            <Button variant="primary" onClick={castAgain}>
                {volt.text('fishing.cast_again')}
            </Button>
            <Button variant="secondary" onClick={openBucket}>
                {volt.text('fishing.bucket.open')}
            </Button>
        </div>
    </div>
);
