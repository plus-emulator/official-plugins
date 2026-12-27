import { useEffect, useState } from 'react';
import type { VoltPluginApi } from 'volt-plugin-sdk';
import { GetRoomContentLoader } from 'volt-plugin-sdk/renderer';
import { LayoutFurniImageView } from 'volt-plugin-sdk/volt';
import type { SlotView } from './messages.gen';

const LOOK_MS = 200;
const LOOKS = 40;
const FULL_SIZE = 64;
/** The numbers from 100 are the moves between two states, not states. */
const FIRST_MOVE = 100;

interface Look {
    readonly directions: readonly number[];
    readonly states: readonly number[];
}

/** The directions and states that the picture file of the furni has, or null while the file loads. */
const statesOf = (className: string): Look | null => {
    const data = GetRoomContentLoader().getCollection(className.split('*')[0])?.data;

    if (!data) return null;

    const directions = ((data.logic as { model?: { directions?: number[] } } | undefined)?.model?.directions ?? []).map((angle) => Math.round(angle / 45) % 8);
    const animations = data.visualizations?.find((one) => one.size === FULL_SIZE)?.animations ?? {};
    const states = Object.keys(animations).map(Number).filter((state) => state >= 0 && state < FIRST_MOVE);

    return { directions: [...new Set(directions)].sort(), states: [...new Set([0, ...states])].sort((a, b) => a - b) };
};

interface OptionsProps {
    volt: VoltPluginApi;
    furni: SlotView;
    onChange(furni: SlotView): void;
    onReplace(): void;
    onRemove(): void;
}

/** The direction and the state of the furni in a slot, and the buttons to change or remove it. */
export const Options = ({ volt, furni, onChange, onReplace, onRemove }: OptionsProps) => {
    const className = volt.gameData.furni(furni.typeId, furni.wall ? 'wall' : 'floor')?.className ?? '';
    const [look, setLook] = useState<Look | null>(() => statesOf(className));

    useEffect(() => {
        let looks = 0;
        const timer = setInterval(() => {
            const now = statesOf(className);

            if (now) setLook(now);
            if (now || ++looks >= LOOKS) clearInterval(timer);
        }, LOOK_MS);

        return () => clearInterval(timer);
    }, [className]);

    const directions = furni.wall ? [] : (look?.directions ?? []);
    const states = furni.wall ? [] : (look?.states ?? []);
    const direction = directions.includes(furni.direction) ? furni.direction : (directions[0] ?? 2);

    const turn = (by: 1 | -1) => onChange({ ...furni, direction: directions[(directions.indexOf(direction) + by + directions.length) % directions.length] });
    const picture = (state: number) => (
        <LayoutFurniImageView productType={furni.wall ? 'i' : 's'} productClassId={furni.typeId} direction={direction} extraData={furni.param} state={state > 0 ? state : -1} />
    );

    return (
        <>
            <div className="buildbar-preview">
                {directions.length > 1 && (
                    <button type="button" className="buildbar-mini" title={volt.text('buildbar.turn.left')} aria-label={volt.text('buildbar.turn.left')} onClick={() => turn(-1)}>
                        <i className="buildbar-arrow is-left" />
                    </button>
                )}
                <div className="buildbar-picture">{picture(furni.state)}</div>
                {directions.length > 1 && (
                    <button type="button" className="buildbar-mini" title={volt.text('buildbar.turn.right')} aria-label={volt.text('buildbar.turn.right')} onClick={() => turn(1)}>
                        <i className="buildbar-arrow is-right" />
                    </button>
                )}
            </div>
            {states.length > 1 && (
                <>
                    <div className="buildbar-label">{volt.text('buildbar.state')}</div>
                    <div className="buildbar-states">
                        {states.map((state, at) => (
                            <button
                                key={state}
                                type="button"
                                className="buildbar-slot"
                                aria-pressed={state === furni.state}
                                aria-label={`${volt.text('buildbar.state')} ${at + 1}`}
                                onClick={() => onChange({ ...furni, state })}>
                                <div className="buildbar-thumb">{picture(state)}</div>
                                <div className="buildbar-number">{at + 1}</div>
                            </button>
                        ))}
                    </div>
                </>
            )}
            <div className="buildbar-actions">
                <button type="button" className="buildbar-button" onClick={onReplace}>
                    {volt.text('buildbar.change')}
                </button>
                <button type="button" className="buildbar-button" onClick={onRemove}>
                    {volt.text('buildbar.remove')}
                </button>
            </div>
        </>
    );
};
