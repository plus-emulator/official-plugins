import { type CSSProperties, useEffect, useLayoutEffect, useRef, useState, useSyncExternalStore } from 'react';
import { Button, LoadingSpinner, Window } from 'volt-plugin-sdk';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { ClockIcon, EmblemShape, PadlockIcon, PixelTicket, TickMark, TicketIcon, TicketShape } from './Icons';
import { cardState, lineFill, type PassState, type Price, type Reward, rewardsOf, type Season, type Tier, tierForSale, tierProgress, timeLeft, type Track } from './pass';
import { PixelPicture, RewardItem, rewardName } from './RewardItem';
import { useAir } from './useAir';
import { XpBar } from './XpBar';

interface PassWindowProps {
    volt: VoltPluginApi;
    season: PluginStore<Season | null>;
    pass: PluginStore<PassState | null>;
    busy: PluginStore<string | null>;
    claim(level: number, track: Track): void;
    buyGoldPass(fromLockedCard?: boolean): void;
    buyLevel(): void;
}

const THEMED = { width: 100, gap: 8, max: 7 };
const AIR = { width: 124, gap: 0, max: 5 };
const LABELS = 100;
const AROUND_COLUMNS = LABELS + 72;

const subscribeToResize = (notify: () => void) => {
    window.addEventListener('resize', notify);

    return () => window.removeEventListener('resize', notify);
};

const useVisibleColumns = ({ width, gap, max }: typeof AIR) =>
    useSyncExternalStore(subscribeToResize, () => Math.max(2, Math.min(max, Math.floor((window.innerWidth - AROUND_COLUMNS + gap) / (width + gap)))));

/** Two pictures fill the width of a card. A tier with more rewards shows the first one and the number of the others. */
const MOST_REWARDS_IN_A_CARD = 2;

const PriceTag = ({ volt, price }: { volt: VoltPluginApi; price: Price }) => (
    <div className="battlepass-price" title={volt.text('battlepass.price', { amount: price.amount.toLocaleString(), currency: volt.gameData.currency(price.currency).name })}>
        <PixelPicture src={volt.gameData.currency(price.currency).iconUrl} />
        <div>{price.amount.toLocaleString()}</div>
    </div>
);

const EndsIn = ({ volt, endsAt }: { volt: VoltPluginApi; endsAt: string }) => {
    const [now, setNow] = useState(() => Date.now());

    useEffect(() => {
        const timer = volt.timers.every(30_000, () => setNow(Date.now()));

        return () => timer.cancel();
    }, [volt]);

    const left = timeLeft(endsAt, now);

    if (!left) return null;

    const { days, hours, minutes } = left;
    const time = volt.text(days > 0 ? 'battlepass.time.days' : hours > 0 ? 'battlepass.time.hours' : 'battlepass.time.minutes', { days, hours, minutes });
    const text = left.isOver ? volt.text('battlepass.season_over') : volt.text('battlepass.ends_in', { time });

    return (
        <div className="battlepass-season__ends">
            <ClockIcon />
            <div>{text}</div>
        </div>
    );
};

const Header = ({ air, volt, season, state, isBusy, buyGoldPass, buyLevel }: { air: boolean; volt: VoltPluginApi; season: Season; state: PassState; isBusy: boolean } & Pick<PassWindowProps, 'buyGoldPass' | 'buyLevel'>) => {
    const progress = tierProgress(season, state.xp);
    // The window has one main action: the gold pass while it is for sale, else a level.
    const sellsGoldPass = !state.goldPass && season.goldPass.amount > 0;

    const tier = volt.text('battlepass.tier', { level: state.level });
    const next = progress.next
        ? volt.text(air ? 'battlepass.remaining' : 'battlepass.next_tier', { xp: (progress.max - progress.value).toLocaleString(), level: progress.next.level })
        : volt.text('battlepass.last_tier');

    return (
        <div className="battlepass-header">
            <div className="battlepass-season">
                {air && (
                    <div className="battlepass-scenery" aria-hidden="true">
                        <img src={volt.asset('img/prizes-background.png')} className="battlepass-skyline" alt="" />
                        <img src={volt.asset('img/prizes-background-stars.png')} className="battlepass-stars" alt="" />
                        <img src={volt.asset('img/frank-tips.png')} className="battlepass-frank" alt="" />
                        <img src={volt.asset('img/reward-gift.png')} className="battlepass-present" alt="" />
                        <img src={volt.asset('img/reward-gift-premium.png')} className="battlepass-present-gold" alt="" />
                    </div>
                )}
                <div className="battlepass-season__name">{season.name}</div>
                <EndsIn volt={volt} endsAt={season.endsAt} />
            </div>
            <div className="battlepass-level">
                {air ? (
                    <div className="battlepass-tier">
                        <PixelTicket track={state.goldPass ? 'Gold' : 'Free'} width={32} />
                        {tier}
                    </div>
                ) : (
                    <div className="battlepass-emblem" data-gold={state.goldPass || undefined} data-wide={state.level > 99 || undefined} title={tier}>
                        <div className="battlepass-plate" />
                        <EmblemShape />
                        <div className="battlepass-emblem__level">{state.level}</div>
                    </div>
                )}
                <div className="battlepass-level__bar">
                    <div className="battlepass-level__caption">
                        <div>{next}</div>
                        <div className="battlepass-level__xp">
                            {progress.next
                                ? volt.text('battlepass.progress', { xp: progress.value.toLocaleString(), next: progress.max.toLocaleString() })
                                : volt.text('battlepass.max_level', { xp: state.xp.toLocaleString() })}
                        </div>
                    </div>
                    <XpBar value={progress.value} max={progress.max} />
                </div>
            </div>
            {season.level.amount > 0 && tierForSale(season, state) && (
                <>
                    <div className="battlepass-divider" />
                    <div className="battlepass-buy">
                        <Button variant={sellsGoldPass ? 'secondary' : 'primary'} disabled={isBusy} onClick={buyLevel}>
                            {volt.text('battlepass.level_up')}
                        </Button>
                        <PriceTag volt={volt} price={season.level} />
                    </div>
                </>
            )}
            <div className="battlepass-divider" />
            <div className="battlepass-gold" data-active={state.goldPass || undefined}>
                <TicketIcon size={33} />
                {state.goldPass ? (
                    <div className="battlepass-gold__active">
                        <div className="battlepass-plate" />
                        <div className="battlepass-gold__text">{volt.text('battlepass.gold.active')}</div>
                    </div>
                ) : sellsGoldPass ? (
                    <div className="battlepass-buy">
                        <Button variant="primary" disabled={isBusy} onClick={() => buyGoldPass()}>
                            {volt.text('battlepass.gold.get')}
                        </Button>
                        <PriceTag volt={volt} price={season.goldPass} />
                    </div>
                ) : (
                    <div className="battlepass-gold__none">{volt.text('battlepass.gold.none')}</div>
                )}
            </div>
        </div>
    );
};

/** The rewards that do not fit in the card. Their names are in the tooltip. */
const MoreRewards = ({ volt, rewards }: { volt: VoltPluginApi; rewards: Reward[] }) => (
    <div className="battlepass-reward" data-small title={rewards.map((reward) => rewardName(volt, reward)).join('\n')}>
        <div className="battlepass-reward__picture">
            <div className="battlepass-reward__more">
                <div>+{rewards.length}</div>
            </div>
        </div>
    </div>
);

/**
 * Centres the content of a footer on a whole pixel, so a button of the theme and the padlock stay sharp. The footer gets the
 * part of a pixel that is left over as room on its right.
 */
const useWholePixelCentre = (selector: string | null) => {
    const footer = useRef<HTMLDivElement>(null);

    useLayoutEffect(() => {
        const element = footer.current;
        const content = selector ? element?.querySelector<HTMLElement>(selector) : null;

        if (!element || !content) return;

        const fit = () => {
            element.style.paddingRight = '';
            const spare = element.clientWidth - content.getBoundingClientRect().width;
            const rest = spare - 2 * Math.floor(spare / 2);

            element.style.paddingRight = rest > 0.01 ? `${rest}px` : '';
        };
        const observer = new ResizeObserver(fit);

        fit();
        observer.observe(content);
        observer.observe(element, { box: 'border-box' });

        return () => {
            observer.disconnect();
            element.style.paddingRight = '';
        };
    }, [selector]);

    return footer;
};

/** The part of each footer that must start on a whole pixel. */
const CENTRED = { later: null, ready: '[data-volt-part="button"]', claimed: null, locked: '.battlepass-card__status', empty: null } as const;

const Card = ({ air, volt, tier, track, state, waiting, claim, buyGoldPass }: { air: boolean; volt: VoltPluginApi; tier: Tier; track: Track; state: PassState; waiting: string | null } & Pick<PassWindowProps, 'claim' | 'buyGoldPass'>) => {
    const cardOf = cardState(tier, track, state);
    const footerRef = useWholePixelCentre(CENTRED[cardOf]);

    const current = (air && tier.level === state.level) || undefined;

    if (cardOf === 'empty') return <div className="battlepass-card" data-track={track} data-current={current} data-state="empty" />;

    const rewards = rewardsOf(tier, track);
    const shown = rewards.length > MOST_REWARDS_IN_A_CARD ? rewards.slice(0, 1) : rewards;
    const more = rewards.slice(shown.length);
    const isWaiting = waiting === `${track}:${tier.level}`;
    const status = cardOf === 'later'
        ? volt.text('battlepass.tier.xp', { xp: tier.xpNeeded.toLocaleString() })
        : volt.text(`battlepass.${cardOf === 'ready' ? 'claim' : cardOf}`);
    const click = cardOf === 'ready' ? () => claim(tier.level, track) : cardOf === 'locked' ? () => buyGoldPass(true) : undefined;

    // The whole card takes the click, so the "Claim" button only shows the action in the look of the theme.
    return (
        <button
            type="button"
            className="battlepass-card"
            data-track={track}
            data-state={cardOf}
            aria-label={air ? [volt.text('battlepass.tier', { level: tier.level }), ...rewards.map((reward) => rewardName(volt, reward)), status].join(', ') : undefined}
            data-current={current}
            data-reached={tier.xpNeeded <= state.xp || undefined}
            data-waiting={isWaiting || undefined}
            disabled={!click || waiting !== null}
            onClick={click}
        >
            <div className="battlepass-card__rewards" data-count={shown.length + (more.length > 0 ? 1 : 0)}>
                {shown.map((reward, index) => (
                    <RewardItem key={index} volt={volt} reward={reward} small={rewards.length > 1} claimed={!air && cardOf === 'claimed'} air={air} />
                ))}
                {more.length > 0 && <MoreRewards volt={volt} rewards={more} />}
            </div>
            <div className="battlepass-card__footer" ref={footerRef}>
                {cardOf === 'ready' ? (
                    <Button variant="secondary" disabled={waiting !== null}>
                        {status}
                    </Button>
                ) : air ? (
                    <div title={status}>{cardOf === 'claimed' ? <TickMark /> : <PadlockIcon />}</div>
                ) : cardOf === 'locked' ? (
                    <div className="battlepass-card__status">
                        <div className="battlepass-card__locked">
                            <PadlockIcon />
                        </div>
                        <div>{status}</div>
                    </div>
                ) : (
                    <div>{status}</div>
                )}
            </div>
        </button>
    );
};

/** The name of a track on a ticket. */
const TrackLabel = ({ track, text, air, active }: { track: Track; text: string; air: boolean; active?: string }) => air ? (
    <div className="battlepass-label" data-track={track}>
        <PixelTicket track={track} width={64} />
        {text}
        {active && <div className="battlepass-active"><TickMark />{active}</div>}
    </div>
) : (
    <div className="battlepass-label" data-track={track}>
        <div className="battlepass-ticket">
            <div className="battlepass-plate" />
            <TicketShape />
            <div className="battlepass-ticket__text">{text}</div>
        </div>
    </div>
);

const Arrow = ({ air, side, disabled, label, onClick }: { air: boolean; side: 'left' | 'right'; disabled: boolean; label: string; onClick(): void }) => (
    <button type="button" className={air ? 'battlepass-page' : 'battlepass-arrow'} data-side={side} disabled={disabled} onClick={onClick} aria-label={label} title={label}>
        {air ? (
            <Button variant="secondary" disabled={disabled}>{side === 'left' ? '<' : '>'}</Button>
        ) : (
            <svg width="10" height="10" viewBox="0 0 10 10" aria-hidden="true">
                <path d={side === 'left' ? 'M6.5 1.5L3 5l3.5 3.5' : 'M3.5 1.5L7 5 3.5 8.5'} fill="none" stroke="currentColor" strokeWidth="1.75" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
        )}
    </button>
);

const Tracks = ({ air, visibleColumns, volt, season, state, waiting, claim, buyGoldPass }: { air: boolean; visibleColumns: number; volt: VoltPluginApi; season: Season; state: PassState; waiting: string | null } & Pick<PassWindowProps, 'claim' | 'buyGoldPass'>) => {
    const scroller = useRef<HTMLDivElement>(null);
    const tracks = useRef<HTMLDivElement>(null);
    const { gap, width } = air ? AIR : THEMED;
    const [{ column, labels }, setSizes] = useState({ column: width, labels: LABELS });
    const [ends, setEnds] = useState({ left: false, right: false });

    const showArrows = () => {
        const element = scroller.current;

        if (element) setEnds({ left: element.scrollLeft > 1, right: element.scrollLeft + element.clientWidth < element.scrollWidth - 1 });
    };

    const page = (direction: number) => scroller.current?.scrollBy({ left: direction * (visibleColumns - 1) * (column + gap), behavior: 'smooth' });

    // Opens at the tier the player works on now. A reward that waits to be claimed is in view too, when both fit.
    const [firstColumn] = useState(() => {
        const current = air ? season.tiers.findIndex((tier) => tier.level === state.level) : Math.min(state.level, season.tiers.length - 1);
        const half = Math.floor(visibleColumns / 2);
        const firstReady = season.tiers.findIndex((tier) => cardState(tier, 'Free', state) === 'ready' || cardState(tier, 'Gold', state) === 'ready');

        return Math.max(0, firstReady === -1 ? current - half : Math.max(Math.min(firstReady, current - half), current - visibleColumns + 1));
    });

    // The first column in view follows the scrolling, so new column sizes keep the place of the player.
    const shownColumn = useRef(firstColumn);

    const onScroll = () => {
        if (scroller.current) shownColumn.current = Math.round(scroller.current.scrollLeft / (column + gap));
        showArrows();
    };

    useLayoutEffect(() => {
        if (scroller.current) scroller.current.scrollLeft = shownColumn.current * (column + gap);
        showArrows();
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [column, gap, season.tiers.length]);

    // A window that is wider than its columns, as on a phone, makes the columns wider, so they fill it. A column keeps an
    // even width, so the pictures in it start on whole pixels, and the label column takes the pixels that are left.
    useLayoutEffect(() => {
        const element = tracks.current;

        if (!element) return;

        const measure = () => {
            const room = element.clientWidth - LABELS - gap - gap * (visibleColumns - 1);
            const even = Math.max(air ? 88 : width, Math.floor(room / visibleColumns / 2) * 2);

            setSizes({ column: even, labels: LABELS + Math.max(0, room - even * visibleColumns) });
            showArrows();
        };
        const observer = new ResizeObserver(measure);

        measure();
        observer.observe(element);

        return () => observer.disconnect();
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [visibleColumns, air, width, gap]);

    // A mouse wheel moves the tiers sideways.
    useEffect(() => {
        const element = scroller.current;

        if (!element) return;

        const onWheel = (event: WheelEvent) => {
            if (Math.abs(event.deltaY) <= Math.abs(event.deltaX)) return;

            event.preventDefault();
            element.scrollLeft += event.deltaY;
        };

        element.addEventListener('wheel', onWheel, { passive: false });

        return () => element.removeEventListener('wheel', onWheel);
    }, []);

    return (
        <div className="battlepass-tracks" ref={tracks} style={{ '--bp-visible': visibleColumns, '--battlepass-width': `${width}px`, '--bp-gap': `${gap}px`, '--bp-column': `${column}px`, '--battlepass-labels': `${labels}px` } as CSSProperties}>
            <div className="battlepass-labels">
                <TrackLabel air={air} active={state.goldPass ? volt.text('battlepass.active') : undefined} track="Gold" text={volt.text('battlepass.track.gold')} />
                <div className="battlepass-labels__arrows">
                    <Arrow air={air} side="left" disabled={!ends.left} label={volt.text('battlepass.scroll.back')} onClick={() => page(-1)} />
                    <Arrow air={air} side="right" disabled={!ends.right} label={volt.text('battlepass.scroll.next')} onClick={() => page(1)} />
                </div>
                <TrackLabel air={air} track="Free" text={volt.text('battlepass.track.free')} />
            </div>
            <div className="battlepass-scroller" ref={scroller} onScroll={onScroll}>
                <div className="battlepass-grid" style={{ '--battlepass-tiers': season.tiers.length } as CSSProperties}>
                    {season.tiers.map((tier) => (
                        <Card air={air} key={`gold-${tier.level}`} volt={volt} tier={tier} track="Gold" state={state} waiting={waiting} claim={claim} buyGoldPass={buyGoldPass} />
                    ))}
                    {!air && (
                        <div className="battlepass-line">
                            <div className="battlepass-line__fill" style={{ width: lineFill(season, state.xp, column, gap) }} />
                        </div>
                    )}
                    {season.tiers.map((tier, index) => (
                        <div
                            key={`point-${tier.level}`}
                            className="battlepass-point"
                            style={{ gridColumn: index + 1 }}
                            data-reached={tier.xpNeeded <= state.xp || undefined}
                            data-current={tier.level === state.level || undefined}
                            title={volt.text('battlepass.tier.xp', { xp: tier.xpNeeded.toLocaleString() })}
                            data-wide={tier.level > 99 || undefined}
                        >
                            <div>{air ? volt.text('battlepass.tier', { level: tier.level }) : tier.level}</div>
                        </div>
                    ))}
                    {season.tiers.map((tier) => (
                        <Card air={air} key={`free-${tier.level}`} volt={volt} tier={tier} track="Free" state={state} waiting={waiting} claim={claim} buyGoldPass={buyGoldPass} />
                    ))}
                </div>
            </div>
        </div>
    );
};

export const PassWindow = ({ volt, season: seasonStore, pass, busy, claim, buyGoldPass, buyLevel }: PassWindowProps) => {
    const air = useAir();
    const visibleColumns = useVisibleColumns(air ? AIR : THEMED);
    const season = seasonStore.use();
    const state = pass.use();
    const waiting = busy.use();
    const title = volt.text('battlepass.title');

    // Between the season and the state of a new season, the state still names the season before.
    if (!season || !state || (season.id > 0 && state.seasonId !== season.id))
        return (
            <Window title={title} width={420}>
                <LoadingSpinner />
            </Window>
        );

    if (season.id <= 0)
        return (
            <Window title={title} width={420}>
                <div className="battlepass" data-empty>
                    <TicketIcon size={44} />
                    <div>{volt.text('battlepass.no_season')}</div>
                </div>
            </Window>
        );

    return (
        <Window title={title}>
            <div className={air ? 'battlepass battlepass--air' : 'battlepass'}>
                <Header air={air} volt={volt} season={season} state={state} isBusy={waiting !== null} buyGoldPass={buyGoldPass} buyLevel={buyLevel} />
                <Tracks air={air} visibleColumns={visibleColumns} key={`${season.id}:${air ? visibleColumns : 'themed'}`} volt={volt} season={season} state={state} waiting={waiting} claim={claim} buyGoldPass={buyGoldPass} />
            </div>
        </Window>
    );
};
