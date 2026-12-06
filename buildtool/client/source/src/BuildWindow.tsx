import { useEffect, useState } from 'react';
import { Button, Checkbox, Input, Window } from 'volt-plugin-sdk';
import type { PluginStore, RoomArea, VoltPluginApi } from 'volt-plugin-sdk';
import type { Direction, Grow, SelectionMessage } from './messages.gen';

export interface Tool {
    selectArea(area: RoomArea): void;
    grow(how: Grow): void;
    clear(): void;
    move(direction: Direction): void;
    copy(direction: Direction): void;
    setHeight(height: number): void;
    raise(by: number): void;
    setState(state: number): void;
    rotate(rotation: number): void;
    pickUp(): void;
    undo(): void;
    redo(): void;
}

interface BuildWindowProps {
    volt: VoltPluginApi;
    selection: PluginStore<SelectionMessage>;
    status: PluginStore<string>;
    busy: PluginStore<boolean>;
    clickSelects: PluginStore<boolean>;
    tool: Tool;
}

/** The values of the number fields. They stay while the page runs, also when the window closes. */
const fields = { height: '0', step: '0.1', state: '1', rotation: '2' };

/** A number from a field. A comma works as the decimal mark too, as players type it in Dutch and German. */
const parse = (text: string) => (text.trim() === '' ? Number.NaN : Number(text.replace(',', '.')));

const isHeight = (value: number) => value >= 0 && value <= 40;
const isWhole = (value: number, highest: number) => Number.isInteger(value) && value >= 0 && value <= highest;

/** The room is drawn from the side: north is up and right on the screen, east is down and right. */
const PAD: { direction: Direction; turn: number }[] = [
    { direction: 'West', turn: -45 },
    { direction: 'North', turn: 45 },
    { direction: 'South', turn: -135 },
    { direction: 'East', turn: 135 }
];

const Arrow = ({ turn }: { turn: number }) => (
    <svg aria-hidden="true" className="buildtool-arrow" viewBox="0 0 12 12" style={{ transform: `rotate(${turn}deg)` }}>
        <path d="M6 1 L10.5 6 H7.5 V11 H4.5 V6 H1.5 Z" fill="currentColor" />
    </svg>
);

const Pad = ({ volt, label, disabled, onPick }: { volt: VoltPluginApi; label: string; disabled: boolean; onPick(direction: Direction): void }) => (
    <div className="buildtool-pad">
        <div className="buildtool-label">{label}</div>
        <div className="buildtool-pad__keys">
            {PAD.map(({ direction, turn }) => (
                <Button key={direction} disabled={disabled} onClick={() => onPick(direction)}>
                    <Arrow turn={turn} />
                    <span className="buildtool-hidden">{volt.text(`buildtool.direction.${direction.toLowerCase()}`)}</span>
                </Button>
            ))}
        </div>
    </div>
);

const Field = ({ value, onChange }: { value: string; onChange(value: string): void }) => (
    <div className="buildtool-field">
        <Input type="text" value={value} maxLength={6} onChange={onChange} />
    </div>
);

export const BuildWindow = ({ volt, selection, status, busy, clickSelects, tool }: BuildWindowProps) => {
    const { count, limit, canUndo, canRedo, furni } = selection.use();
    const room = volt.state.room.use();
    const message = status.use();
    const isBusy = busy.use();
    const selects = clickSelects.use();
    const [{ height, step, state, rotation }, setValues] = useState(fields);
    const set = (name: keyof typeof fields, value: string) => {
        fields[name] = value;
        setValues({ ...fields });
    };

    useEffect(() => volt.roomTools.highlightFurni(furni), [volt, furni]);
    useEffect(() => () => volt.roomTools.highlightFurni([]), [volt]);
    useEffect(() => (selects ? volt.roomTools.onAreaSelect(tool.selectArea).remove : undefined), [volt, tool, selects]);

    if (!room) {
        return (
            <Window title={volt.text('buildtool.title')} width={268}>
                <div className="buildtool buildtool-note">{volt.text('buildtool.no_room')}</div>
            </Window>
        );
    }

    const idle = !isBusy && count > 0;
    const heightValue = parse(height);
    const stepValue = parse(step);
    const stateValue = parse(state);
    const rotationValue = parse(rotation);
    const hasRights = room.isOwner || room.controllerLevel > 0;

    return (
        <Window title={volt.text('buildtool.title')} width={268}>
            <div className="buildtool">
                <section className="buildtool-section">
                    <Checkbox checked={selects} label={volt.text('buildtool.click_selects')} onChange={(checked) => clickSelects.set(checked)} />
                    <div className="buildtool-note">{volt.text('buildtool.drag_hint')}</div>
                    <div className="buildtool-count">{volt.text(count === 1 ? 'buildtool.selected.one' : 'buildtool.selected', { count, limit })}</div>
                    <div className="buildtool-row buildtool-row--three">
                        <Button disabled={!idle} onClick={() => tool.grow('Area')}>
                            {volt.text('buildtool.area')}
                        </Button>
                        <Button disabled={!idle} onClick={() => tool.grow('SameKind')}>
                            {volt.text('buildtool.same_kind')}
                        </Button>
                        <Button disabled={!idle} onClick={tool.clear}>
                            {volt.text('buildtool.clear')}
                        </Button>
                    </div>
                </section>

                <section className="buildtool-section buildtool-pads">
                    <Pad volt={volt} label={volt.text('buildtool.move')} disabled={!idle} onPick={tool.move} />
                    <Pad volt={volt} label={volt.text('buildtool.copy')} disabled={!idle} onPick={tool.copy} />
                </section>

                <section className="buildtool-section buildtool-grid">
                    <div className="buildtool-label">{volt.text('buildtool.height')}</div>
                    <Field value={height} onChange={(value) => set('height', value)} />
                    <Button disabled={!idle || !isHeight(heightValue)} onClick={() => tool.setHeight(heightValue)}>
                        {volt.text('buildtool.set')}
                    </Button>

                    <div className="buildtool-label">{volt.text('buildtool.step')}</div>
                    <Field value={step} onChange={(value) => set('step', value)} />
                    <div className="buildtool-row">
                        <Button disabled={!idle || !(stepValue > 0 && isHeight(stepValue))} onClick={() => tool.raise(stepValue)}>
                            <Arrow turn={0} />
                            <span className="buildtool-hidden">{volt.text('buildtool.up')}</span>
                        </Button>
                        <Button disabled={!idle || !(stepValue > 0 && isHeight(stepValue))} onClick={() => tool.raise(-stepValue)}>
                            <Arrow turn={180} />
                            <span className="buildtool-hidden">{volt.text('buildtool.down')}</span>
                        </Button>
                    </div>

                    <div className="buildtool-label">{volt.text('buildtool.state')}</div>
                    <Field value={state} onChange={(value) => set('state', value)} />
                    <Button disabled={!idle || !isWhole(stateValue, 999)} onClick={() => tool.setState(stateValue)}>
                        {volt.text('buildtool.set')}
                    </Button>

                    <div className="buildtool-label">{volt.text('buildtool.rotation')}</div>
                    <Field value={rotation} onChange={(value) => set('rotation', value)} />
                    <Button disabled={!idle || !isWhole(rotationValue, 7)} onClick={() => tool.rotate(rotationValue)}>
                        {volt.text('buildtool.set')}
                    </Button>
                </section>

                <section className="buildtool-section buildtool-row buildtool-row--three">
                    <Button disabled={isBusy || !canUndo} onClick={tool.undo}>
                        {volt.text('buildtool.undo')}
                    </Button>
                    <Button disabled={isBusy || !canRedo} onClick={tool.redo}>
                        {volt.text('buildtool.redo')}
                    </Button>
                    <Button variant="danger" disabled={!idle} onClick={tool.pickUp}>
                        {volt.text('buildtool.pick_up')}
                    </Button>
                </section>

                {(message || !hasRights) && <div className="buildtool-note">{message || volt.text('buildtool.no_rights')}</div>}
            </div>
        </Window>
    );
};
