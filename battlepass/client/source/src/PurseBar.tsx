import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { PixelTicket, TicketIcon } from './Icons';
import { isCurrentSeason, type PassState, type Season, tierProgress } from './pass';
import { useAir } from './useAir';
import { XpBar } from './XpBar';

export const PurseBar = ({ volt, season: seasonStore, pass }: { volt: VoltPluginApi; season: PluginStore<Season | null>; pass: PluginStore<PassState | null> }) => {
    const season = seasonStore.use();
    const state = pass.use();
    const air = useAir();

    if (!season || !isCurrentSeason(season, state)) return null;

    const progress = tierProgress(season, state.xp);
    const title = volt.text('battlepass.title');

    return (
        <button
            type="button"
            className={air ? 'battlepass-purse battlepass-purse--air' : 'battlepass-purse'}
            data-gold={state.goldPass || undefined}
            title={title}
            onClick={() => volt.windows.open('battlepass.main')}
        >
            {air ? (
                <>
                    <PixelTicket track={state.goldPass ? 'Gold' : 'Free'} width={32} />
                    <div className="battlepass-purse__caption">
                        <div>{title}</div>
                        <div className="battlepass-purse__tier">{volt.text('battlepass.tier', { level: state.level })}</div>
                    </div>
                </>
            ) : (
                <>
                    <TicketIcon />
                    <div className="battlepass-purse__level">{volt.text('battlepass.purse', { level: state.level })}</div>
                </>
            )}
            <div className="battlepass-purse__bar">
                <XpBar value={progress.value} max={progress.max} />
            </div>
        </button>
    );
};
