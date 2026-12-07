import type { CSSProperties } from 'react';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { FloatArt } from './FishArt';
import type { SpotMessage } from './messages.gen';
import type { Session } from './session';

interface PromptProps {
    volt: VoltPluginApi;
    spot: PluginStore<SpotMessage>;
    session: PluginStore<Session>;
    cast(): void;
    strike(): void;
    reelIn(): void;
}

const Bobber = () => (
    <div className="fishing-bobber" aria-hidden="true">
        <i className="fishing-bobber__ripple" />
        <i className="fishing-bobber__ripple fishing-bobber__ripple--late" />
        <FloatArt scale={2} />
    </div>
);

/** The fishing action above the chat bar: cast, wait for a bite, strike. A typed command keeps the room for the command list. */
export const Prompt = ({ volt, spot, session, cast, strike, reelIn }: PromptProps) => {
    const { near } = spot.use();
    const current = session.use();
    const { text } = volt.chat.field.use();
    const room = volt.state.room.use();

    if (!room || text.startsWith(':')) return null;

    switch (current.phase) {
        case 'idle':
        case 'caught':
        case 'casting':
            return near ? (
                <div className="fishing-prompt-row">
                    <button type="button" className="fishing-prompt" data-kind="cast" disabled={current.phase === 'casting'} onClick={cast}>
                        <img className="fishing-prompt__icon" src={volt.asset('img/icon.png')} alt="" width={32} height={32} />
                        <div className="fishing-prompt__text">
                            <div className="fishing-prompt__title">{volt.text('fishing.cast')}</div>
                            <div className="fishing-prompt__sub">{volt.text('fishing.cast.sub')}</div>
                        </div>
                    </button>
                </div>
            ) : null;
        case 'waiting':
            return (
                <div className="fishing-prompt-row">
                    <div className="fishing-prompt" data-kind="waiting" role="status">
                        <Bobber />
                        <div className="fishing-prompt__text">
                            <div className="fishing-prompt__title">{volt.text('fishing.waiting')}</div>
                            <div className="fishing-prompt__sub">{volt.text('fishing.waiting.sub')}</div>
                        </div>
                        <button type="button" className="fishing-prompt__small" onClick={reelIn}>
                            {volt.text('fishing.reel_in')}
                        </button>
                    </div>
                </div>
            );
        case 'bite':
        case 'striking':
            return (
                <div className="fishing-prompt-row">
                    <button
                        type="button"
                        className="fishing-prompt"
                        data-kind="bite"
                        disabled={current.phase === 'striking'}
                        onClick={strike}
                        style={{ '--fishing-strike-ms': `${current.phase === 'bite' ? current.strikeMs : 0}ms` } as CSSProperties}
                    >
                        <div className="fishing-prompt__alert" aria-hidden="true">
                            !
                        </div>
                        <div className="fishing-prompt__text">
                            <div className="fishing-prompt__title">{volt.text('fishing.bite')}</div>
                            <div className="fishing-prompt__sub">{volt.text('fishing.bite.sub')}</div>
                        </div>
                        <i className="fishing-prompt__timer" />
                    </button>
                </div>
            );
        case 'missed':
            return (
                <div className="fishing-prompt-row">
                    <div className="fishing-prompt" data-kind="missed" role="status">
                        <div className="fishing-prompt__text">
                            <div className="fishing-prompt__title">{volt.text(current.reason)}</div>
                        </div>
                    </div>
                </div>
            );
        default:
            return null;
    }
};
