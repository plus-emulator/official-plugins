import { type ReactNode, useEffect, useState } from 'react';
import { Button, LoadingSpinner, type PluginStore, type VoltPluginApi, Window } from 'volt-plugin-sdk';
import type { RewardLine, StateMessage, VerifyAnswer } from './messages.gen';
import { RewardArt, RewardTile } from './Reward';
import { formatClock, nextBonusDay, OUTCOME_KEYS, streakTrack, timeLeft, type View } from './vote';

export interface VoteActions {
    voteNow(): void;
    /** The window closed. A vote page in it must not stay for later, because its link stops working. */
    closed(): void;
    later(): void;
    snooze(): void;
    back(): void;
    retry(): void;
    openInBrowser(): void;
    close(): void;
}

/** Draws again every 30 seconds, so a time that counts down stays right. */
const useMinuteClock = () => {
    const [now, setNow] = useState(Date.now());

    useEffect(() => {
        const timer = window.setInterval(() => setNow(Date.now()), 30_000);

        return () => window.clearInterval(timer);
    }, []);

    return now;
};

const Icon = ({ volt, name }: { volt: VoltPluginApi; name: string }) => <img className="habboretros-icon" src={volt.asset(`img/${name}.png`)} alt="" draggable={false} />;

const Rewards = ({ volt, rewards, bonus, room }: { volt: VoltPluginApi; rewards: readonly RewardLine[]; bonus?: boolean; room?: number }) => (
    <div className="habboretros-rewards" data-count={Math.min(rewards.length, 4)}>
        {rewards.map((reward, index) => (
            <RewardTile key={index} volt={volt} reward={reward} bonus={bonus} room={room} />
        ))}
    </div>
);

/** After a vote the next day of the streak waits for the next vote, so it is not "today". */
const StreakTrack = ({ volt, state, canVote }: { volt: VoltPluginApi; state: StateMessage; canVote: boolean }) => {
    const days = streakTrack(state);
    const bonusDay = nextBonusDay(state, state.nextDay);
    let hint: string;

    // The days to vote for the bonus count today, so a bonus tomorrow needs 2 more days.
    if (bonusDay === null) hint = volt.text('habboretros.streak.keep');
    else if (bonusDay === state.nextDay) hint = volt.text(canVote ? 'habboretros.streak.bonus_today' : 'habboretros.streak.bonus_next');
    else hint = volt.text('habboretros.streak.bonus_in', { days: bonusDay - state.streak });

    return (
        <section className="habboretros-streak">
            <div className="habboretros-streak__head">
                <Icon volt={volt} name="flame" />
                <div className="habboretros-streak__title">
                    <div className="habboretros-streak__count">
                        {state.streak === 0 ? volt.text('habboretros.streak.none') : volt.text(state.streak === 1 ? 'habboretros.streak.day' : 'habboretros.streak.days', { days: state.streak })}
                    </div>
                    <div className="habboretros-streak__hint">{hint}</div>
                </div>
                {state.bestStreak > 0 && <div className="habboretros-streak__best">{volt.text('habboretros.streak.best', { days: state.bestStreak })}</div>}
            </div>
            <ol className="habboretros-track">
                {days.map((day) => (
                    <li key={day.day} className="habboretros-track__day" data-done={day.done || undefined} data-next={day.next || undefined} data-bonus={day.bonus.length > 0 || undefined}>
                        <div className="habboretros-track__node">
                            {day.bonus.length > 0 ? <RewardArt volt={volt} reward={day.bonus[0]} room={28} /> : day.done ? <Icon volt={volt} name="tick" /> : <span>{day.day}</span>}
                        </div>
                        <div className="habboretros-track__label">
                            {day.next ? volt.text(canVote ? 'habboretros.streak.today' : 'habboretros.streak.next_vote') : volt.text('habboretros.streak.day_short', { day: day.day })}
                        </div>
                    </li>
                ))}
            </ol>
        </section>
    );
};

const Main = ({ volt, state, actions, preview }: { volt: VoltPluginApi; state: StateMessage; actions: VoteActions; preview: boolean }) => {
    const now = useMinuteClock();

    if (!state.configured) {
        return (
            <Notice volt={volt} icon="info" title={volt.text('habboretros.not_set_up.title')} text={volt.text('habboretros.not_set_up.text')}>
                <Button variant="secondary" onClick={actions.close}>{volt.text('habboretros.close')}</Button>
            </Notice>
        );
    }

    const canVote = state.canVote || preview;
    const bonusToday = state.milestones.length > 0 ? streakTrack(state).find((day) => day.next)?.bonus ?? [] : [];

    return (
        <>
            <section className="habboretros-hero" data-voted={!canVote || undefined}>
                <div className="habboretros-hero__shine" aria-hidden />
                {canVote ? (
                    <>
                        <div className="habboretros-hero__kicker">{volt.text('habboretros.main.kicker')}</div>
                        <Rewards volt={volt} rewards={state.today} room={64} />
                        {bonusToday.length > 0 && (
                            <div className="habboretros-hero__bonus">
                                <span>{volt.text('habboretros.main.bonus_today')}</span>
                                <Rewards volt={volt} rewards={bonusToday} bonus room={36} />
                            </div>
                        )}
                    </>
                ) : state.collect ? (
                    <>
                        <Icon volt={volt} name="gift" />
                        <div className="habboretros-hero__title">{volt.text('habboretros.collect.title')}</div>
                        <div className="habboretros-hero__time">{volt.text('habboretros.collect.text')}</div>
                    </>
                ) : (
                    <>
                        <Icon volt={volt} name="voted" />
                        <div className="habboretros-hero__title">{volt.text('habboretros.voted.title')}</div>
                        <div className="habboretros-hero__time">{volt.text('habboretros.voted.next', { time: timeLeft(volt, new Date(state.nextVoteAt), now) })}</div>
                    </>
                )}
            </section>
            <StreakTrack volt={volt} state={state} canVote={canVote || state.collect} />
            <div className="habboretros-actions">
                {canVote ? (
                    <>
                        <div className="habboretros-actions__main">
                            <Button variant="primary" onClick={actions.voteNow}>
                                {volt.text('habboretros.main.vote')}
                            </Button>
                        </div>
                        <div className="habboretros-actions__row">
                            <Button variant="secondary" onClick={actions.later}>{volt.text('habboretros.main.later')}</Button>
                            <Button variant="secondary" onClick={actions.snooze}>{volt.text('habboretros.main.snooze')}</Button>
                        </div>
                    </>
                ) : state.collect ? (
                    <>
                        <div className="habboretros-actions__main">
                            <Button variant="primary" onClick={actions.voteNow}>
                                {volt.text('habboretros.collect.button')}
                            </Button>
                        </div>
                        <div className="habboretros-actions__row">
                            <Button variant="secondary" onClick={actions.close}>{volt.text('habboretros.close')}</Button>
                            <Button variant="secondary" onClick={actions.snooze}>{volt.text('habboretros.main.snooze')}</Button>
                        </div>
                    </>
                ) : (
                    <div className="habboretros-actions__row">
                        <Button variant="secondary" onClick={actions.close}>{volt.text('habboretros.close')}</Button>
                    </div>
                )}
            </div>
        </>
    );
};

const Notice = ({ volt, icon, title, text, children }: { volt: VoltPluginApi; icon: string; title: string; text: string; children?: ReactNode }) => (
    <div className="habboretros-notice" data-icon={icon}>
        <div className="habboretros-notice__badge">
            <Icon volt={volt} name={icon} />
        </div>
        <div className="habboretros-notice__title">{title}</div>
        <div className="habboretros-notice__text">{text}</div>
        <div className="habboretros-actions__row">{children}</div>
    </div>
);

const Frame = ({ volt, url, actions, frame }: { volt: VoltPluginApi; url: string; actions: VoteActions; frame: { current: HTMLIFrameElement | null } }) => (
    <div className="habboretros-frame">
        <div className="habboretros-frame__box">
            <iframe ref={(element) => void (frame.current = element)} src={url} title="HabboRetros" sandbox="allow-scripts allow-forms allow-same-origin allow-popups" referrerPolicy="no-referrer" />
        </div>
        <div className="habboretros-actions__row">
            <Button variant="secondary" onClick={actions.back}>{volt.text('habboretros.frame.back')}</Button>
            <Button variant="secondary" onClick={actions.openInBrowser}>{volt.text('habboretros.frame.browser')}</Button>
        </div>
    </div>
);

const Granted = ({ volt, answer, actions }: { volt: VoltPluginApi; answer: VerifyAnswer; actions: VoteActions }) => (
    <>
        <section className="habboretros-hero" data-result>
            <div className="habboretros-hero__shine" aria-hidden />
            <div className="habboretros-burst" aria-hidden>
                {Array.from({ length: 12 }, (_, index) => (
                    <i key={index} />
                ))}
            </div>
            <div className="habboretros-hero__title">{volt.text(answer.test ? 'habboretros.test.title' : 'habboretros.result.title')}</div>
            <Rewards volt={volt} rewards={answer.rewards} room={64} />
            {!answer.test && <div className="habboretros-hero__day">{volt.text('habboretros.result.streak', { day: answer.streak })}</div>}
        </section>
        {answer.bonus.length > 0 && (
            <section className="habboretros-bonus">
                <div className="habboretros-bonus__title">
                    <Icon volt={volt} name="gift" />
                    {volt.text('habboretros.result.bonus', { day: answer.streak })}
                </div>
                <Rewards volt={volt} rewards={answer.bonus} bonus room={80} />
            </section>
        )}
        <div className="habboretros-next">{answer.test ? volt.text('habboretros.test.text') : volt.text('habboretros.result.next', { time: formatClock(new Date(answer.nextVoteAt)) })}</div>
        <div className="habboretros-actions">
            <div className="habboretros-actions__main">
                <Button variant="primary" onClick={actions.close}>
                    {volt.text('habboretros.result.done')}
                </Button>
            </div>
        </div>
    </>
);

/** HabboRetros did not look at the token, so the same token can go again. */
const SAME_TOKEN = new Set(['Unreachable', 'RateLimited', 'SlowDown', 'no_answer']);

/** A new vote link can help. The other outcomes are final for this vote. */
const NEW_LINK = new Set(['Expired', 'Invalid', 'link_failed', 'popup_blocked']);

const WRONG_TEST_PLAYER = new Set(['SharedConnection', 'SetupNeedsCheck']);

const OutcomeNotice = ({ volt, code, actions }: { volt: VoltPluginApi; code: string; actions: VoteActions }) => {
    const known = (OUTCOME_KEYS as Record<string, string>)[code] ?? `habboretros.problem.${code}`;
    const key = volt.text(known) === known ? 'habboretros.problem.other' : known;
    const icon = code === 'Pending' ? 'clock' : code === 'SharedConnection' || code === 'AlreadyRewarded' || code === 'AlreadyUsed' ? 'info' : 'warning';

    return (
        <Notice volt={volt} icon={icon} title={volt.text(`${key}_title`)} text={volt.text(key)}>
            {(SAME_TOKEN.has(code) || NEW_LINK.has(code)) && (
                <Button variant="secondary" onClick={SAME_TOKEN.has(code) ? actions.retry : actions.back}>
                    {volt.text('habboretros.try_again')}
                </Button>
            )}
            <Button variant="secondary" onClick={actions.close}>{volt.text('habboretros.close')}</Button>
        </Notice>
    );
};

export const VoteWindow = ({
    volt,
    state,
    view,
    preview,
    actions,
    frame
}: {
    volt: VoltPluginApi;
    state: PluginStore<StateMessage | null>;
    view: PluginStore<View>;
    preview: PluginStore<boolean>;
    actions: VoteActions;
    frame: { current: HTMLIFrameElement | null };
}) => {
    const current = state.use();
    const shown = view.use();

    useEffect(() => actions.closed, [actions]);
    const isPreview = preview.use();
    const hotel = current?.hotelName || volt.state.config('hotel.name', '') || volt.text('habboretros.the_hotel');
    let body;

    if (!current) body = <LoadingSpinner />;
    else if (shown.kind === 'main') body = <Main volt={volt} state={current} actions={actions} preview={isPreview} />;
    else if (shown.kind === 'frame') body = <Frame volt={volt} url={shown.url} actions={actions} frame={frame} />;
    else if (shown.kind === 'waiting')
        body = (
            <Notice volt={volt} icon="tab" title={volt.text('habboretros.waiting.title')} text={volt.text('habboretros.waiting.text')}>
                <Button variant="secondary" onClick={actions.openInBrowser}>{volt.text('habboretros.waiting.again')}</Button>
                <Button variant="secondary" onClick={actions.back}>{volt.text('habboretros.frame.back')}</Button>
            </Notice>
        );
    else if (shown.kind === 'checking')
        body = (
            <div className="habboretros-checking">
                <LoadingSpinner />
                <div>{volt.text('habboretros.checking')}</div>
            </div>
        );
    else if (shown.kind === 'result' && shown.answer.outcome === 'Granted') body = <Granted volt={volt} answer={shown.answer} actions={actions} />;
    else if (shown.kind === 'result' && shown.answer.test && WRONG_TEST_PLAYER.has(shown.answer.outcome))
        body = (
            <Notice volt={volt} icon="info" title={volt.text('habboretros.test.wrong_player_title')} text={volt.text('habboretros.test.wrong_player', { id: volt.state.player.get()?.userId ?? '' })}>
                <Button variant="secondary" onClick={actions.close}>{volt.text('habboretros.close')}</Button>
            </Notice>
        );
    else if (shown.kind === 'result') body = <OutcomeNotice volt={volt} code={shown.answer.outcome} actions={actions} />;
    else body = <OutcomeNotice volt={volt} code={shown.code} actions={actions} />;

    return (
        <Window title={volt.text('habboretros.title', { hotel })} width={shown.kind === 'frame' ? 460 : 400}>
            <div className="habboretros" data-view={shown.kind}>
                {body}
            </div>
        </Window>
    );
};

