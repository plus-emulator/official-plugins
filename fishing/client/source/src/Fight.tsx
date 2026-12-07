import { type CSSProperties, useEffect, useRef, useState } from 'react';
import { CurrencyIcon } from 'volt-plugin-sdk';
import type { VoltPluginApi } from 'volt-plugin-sdk';
import { createFight, type FightState } from './fight';
import { weightText } from './fish';
import { FishArt, FloatArt } from './FishArt';
import type { CatchView, FightView, FishView } from './messages.gen';

const INTRO_MS = 900;
const UNDER_WATER = '#0b2a3c';

type Fight = ReturnType<typeof createFight>;

/** One fight per cast. The display above the avatar can be drawn again (a new room view) without a new fish. */
const fights = new Map<number, Fight>();
let water: HTMLElement | null = null;
let current: Fight | null = null;

const fightOf = (cast: number, view: FightView) => {
    let fight = fights.get(cast);

    if (!fight) {
        fights.clear();
        fight = createFight(view);
        fights.set(cast, fight);
    }

    return fight;
};

/** Points the light at the place of the mouse above the water, wherever the mouse is on the screen. */
export const aimAt = (clientX: number) => {
    if (!water || !current) return;

    const rect = water.getBoundingClientRect();

    if (!rect.width) return;

    current.state.aim = Math.min(1, Math.max(0, (clientX - rect.left) / rect.width));
};

/** Moves the light with the arrow keys. */
export const nudge = (by: number) => {
    if (current) current.state.aim = Math.min(1, Math.max(0, current.state.aim + by));
};

/**
 * The fight above the head of the own avatar: the water with the dark shape of the fish, the light of the line, the reel and
 * the strain. The mouse anywhere over the room moves the light, so the room stays in view the whole time.
 */
export const FightHud = ({ volt, cast, view, landing, onEnd }: { volt: VoltPluginApi; cast: number; view: FightView; landing: boolean; onEnd(caught: boolean): void }) => {
    const box = useRef<HTMLDivElement>(null);
    const waterBox = useRef<HTMLDivElement>(null);
    const fishBox = useRef<HTMLDivElement>(null);
    const zone = useRef<HTMLDivElement>(null);
    const reel = useRef<HTMLDivElement>(null);
    const strain = useRef<HTMLDivElement>(null);
    const ended = useRef(onEnd);
    const [started, setStarted] = useState(false);

    ended.current = onEnd;

    useEffect(() => {
        const fight = fightOf(cast, view);
        const { state, step } = fight;
        let frame = 0;
        let last = performance.now();
        const begin = last + INTRO_MS;
        let begun = false;

        current = fight;
        water = waterBox.current;

        let drawnWidth = 0;

        const paint = (now: FightState) => {
            const width = waterBox.current?.clientWidth ?? 0;

            if (width !== drawnWidth && box.current) {
                drawnWidth = width;
                box.current.style.setProperty('--fishing-water-width', `${width}px`);
            }

            if (box.current) {
                box.current.dataset.in = String(now.inZone);
                box.current.dataset.dash = String(now.dashing);
            }

            if (fishBox.current) fishBox.current.style.transform = `translateX(${Math.round(now.fish * width)}px) scaleX(${now.facing})`;
            if (zone.current) zone.current.style.transform = `translateX(${Math.round(now.zone * width)}px)`;

            if (reel.current) reel.current.style.transform = `scaleX(${now.reel.toFixed(3)})`;
            if (strain.current) strain.current.style.transform = `scaleX(${now.strain.toFixed(3)})`;
        };

        const draw = (now: number) => {
            const dt = now - last;
            last = now;

            if (now >= begin && !begun) {
                begun = true;
                setStarted(true);
            }

            if (begun) step(dt);

            paint(state);

            if (state.ended) {
                ended.current(state.ended === 'caught');
                return;
            }

            frame = requestAnimationFrame(draw);
        };

        frame = requestAnimationFrame(draw);

        return () => {
            cancelAnimationFrame(frame);

            if (current === fight) {
                current = null;
                water = null;
            }
        };
    }, [cast, view]);

    const hint = landing ? 'fishing.hud.landing' : started ? 'fishing.hud.hint' : 'fishing.hud.hooked';

    return (
        <div ref={box} className="fishing-hud" data-rarity={view.rarity} data-in="true" style={{ '--fishing-zone': view.zone } as CSSProperties}>
            <div className={`fishing-hud__title ${started ? '' : 'fishing-hud__title--pop'}`}>{volt.text(hint)}</div>
            <div ref={waterBox} className="fishing-hud__water">
                <i className="fishing-hud__waves" />
                <i className="fishing-hud__floor" />
                <div ref={zone} className="fishing-hud__zone">
                    <i className="fishing-hud__beam" />
                    <FloatArt className="fishing-hud__float" />
                </div>
                <div ref={fishBox} className="fishing-hud__fish">
                    <FishArt fish={{ shape: view.shape, pattern: 'Plain', colors: '', image: view.image, name: '' }} scale={2} box={40} shadow={UNDER_WATER} />
                </div>
            </div>
            <div className="fishing-hud__bars">
                <div className="fishing-hud__bar fishing-hud__bar--reel" title={volt.text('fishing.meter.reel')}>
                    <i className="fishing-hud__icon fishing-hud__icon--reel" />
                    <div className="fishing-hud__track">
                        <div ref={reel} className="fishing-hud__fill" />
                    </div>
                </div>
                <div className="fishing-hud__bar fishing-hud__bar--strain" title={volt.text('fishing.meter.strain')}>
                    <i className="fishing-hud__icon fishing-hud__icon--strain" />
                    <div className="fishing-hud__track">
                        <div ref={strain} className="fishing-hud__fill" />
                    </div>
                </div>
            </div>
        </div>
    );
};

/** The landed fish above the head of the own avatar, with its name, weight and price, for a few seconds. */
export const CatchPop = ({ volt, fish, caught }: { volt: VoltPluginApi; fish: FishView; caught: CatchView }) => (
    <div className="fishing-pop" data-rarity={fish.rarity}>
        <div className="fishing-pop__fish">
            <i className="fishing-pop__rays" aria-hidden="true" />
            {Array.from({ length: 6 }, (_, index) => (
                <i key={index} className="fishing-pop__spark" style={{ '--i': index } as CSSProperties} aria-hidden="true" />
            ))}
            <FishArt fish={fish} scale={3} box={110} zoom />
        </div>
        <div className="fishing-pop__card">
            {(caught.newSpecies || caught.record) && (
                <div className={`fishing-pop__tag ${caught.newSpecies ? 'fishing-pop__tag--new' : 'fishing-pop__tag--record'}`}>
                    {volt.text(caught.newSpecies ? 'fishing.new_species' : 'fishing.record')}
                </div>
            )}
            <div className="fishing-pop__name">{fish.name}</div>
            <div className="fishing-pop__facts">
                <div className="fishing-chip" data-rarity={fish.rarity}>
                    {volt.text(`fishing.rarity.${fish.rarity.toLowerCase()}`)}
                </div>
                <div>{weightText(caught.grams)}</div>
                {fish.price.amount > 0 && (
                    <div className="fishing-price">
                        <CurrencyIcon type={fish.price.currency} />
                        <div>{fish.price.amount.toLocaleString()}</div>
                    </div>
                )}
            </div>
        </div>
    </div>
);

/** While the fish is on the line, the whole room follows the mouse, and a click does not walk the avatar off the shore. */
export const AimLayer = () => (
    <div
        className="fishing-aim"
        onPointerMove={(event) => aimAt(event.clientX)}
        onPointerDown={(event) => {
            event.preventDefault();
            event.currentTarget.setPointerCapture(event.pointerId);
            aimAt(event.clientX);
        }}
        onContextMenu={(event) => event.preventDefault()}
    />
);
