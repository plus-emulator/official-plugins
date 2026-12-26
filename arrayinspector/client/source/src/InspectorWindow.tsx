import { useEffect, useRef, useState } from 'react';
import { Button, Input, LoadingSpinner, ScrollArea, Window } from 'volt-plugin-sdk';
import type { PluginStore, VoltPluginApi, WiredVariableTarget } from 'volt-plugin-sdk';
import { type ArrayPage, type Holder, messages } from './messages';

interface InspectorWindowProps {
    volt: VoltPluginApi;
    variable: PluginStore<WiredVariableTarget | null>;
}

type Load = { state: 'loading' } | { state: 'failed' } | { state: 'ready'; page: ArrayPage };

interface Cell {
    index: number;
    field: number;
    value: string;
}

const HOLDERS: Record<WiredVariableTarget['holder'], Holder> = { furni: 'Furni', user: 'User', global: 'Global', context: 'Context' };

/** Furni and user variables have a value for each furni or user, so the player names the owner. */
const hasOwner = (holder: WiredVariableTarget['holder']) => holder === 'furni' || holder === 'user';

export const InspectorWindow = ({ volt, variable }: InspectorWindowProps) => {
    const target = variable.use();

    if (!target) return null;

    return <Inspector key={`${target.holder}:${target.itemId}`} volt={volt} target={target} />;
};

const Inspector = ({ volt, target }: { volt: VoltPluginApi; target: WiredVariableTarget }) => {
    const [ownerText, setOwnerText] = useState('0');
    const [owner, setOwner] = useState(0);
    const [page, setPage] = useState(1);
    const [reloads, setReloads] = useState(0);
    const [load, setLoad] = useState<Load>({ state: 'loading' });
    const [cell, setCell] = useState<Cell | null>(null);
    const [notice, setNotice] = useState('');
    const lastAsk = useRef(0);
    const holder = HOLDERS[target.holder];

    useEffect(() => {
        const ask = ++lastAsk.current;

        setLoad({ state: 'loading' });
        setCell(null);

        volt.messages.request(messages.page, { holder, variable: target.itemId, owner, page }).then(
            (answer) => ask === lastAsk.current && setLoad({ state: 'ready', page: answer }),
            () => ask === lastAsk.current && setLoad({ state: 'failed' })
        );
    }, [volt, holder, target.itemId, owner, page, reloads]);

    const applyOwner = () => {
        const parsed = Number.parseInt(ownerText.trim(), 10);

        setOwner(Number.isFinite(parsed) && parsed > 0 ? parsed : 0);
        setPage(1);
    };

    const save = async () => {
        if (!cell) return;

        try {
            const { result } = await volt.messages.request(messages.set, { holder, variable: target.itemId, owner, ...cell, value: cell.value.trim() });

            setNotice(result === 'Done' ? '' : volt.text(`arrayinspector.set.${result}`));
        } catch {
            setNotice(volt.text('arrayinspector.no_answer'));
        }

        setReloads((count) => count + 1);
    };

    const data = load.state === 'ready' ? load.page : null;
    const fields = data?.fields.length ? data.fields : [{ id: 0, name: volt.text('arrayinspector.value') }];
    const columns = { gridTemplateColumns: `56px repeat(${fields.length}, minmax(60px, 1fr))` };

    return (
        <Window title={volt.text('arrayinspector.title')} width={460}>
            <div className="arrayinspector">
                <div className="arrayinspector-head">
                    <div className="arrayinspector-name">{volt.text('arrayinspector.variable', { name: target.name })}</div>
                    <Button variant="secondary" onClick={() => setReloads((count) => count + 1)}>
                        {volt.text('arrayinspector.refresh')}
                    </Button>
                </div>

                {hasOwner(target.holder) && (
                    <div className="arrayinspector-owner">
                        <div className="arrayinspector-label">{volt.text(`arrayinspector.owner.${target.holder}`)}</div>
                        <Input type="number" value={ownerText} maxLength={10} onChange={setOwnerText} />
                        <Button onClick={applyOwner}>{volt.text('arrayinspector.load')}</Button>
                    </div>
                )}

                {load.state === 'loading' && (
                    <div className="arrayinspector-empty">
                        <LoadingSpinner />
                    </div>
                )}
                {load.state === 'failed' && <div className="arrayinspector-empty">{volt.text('arrayinspector.no_answer')}</div>}
                {data && !data.found && <div className="arrayinspector-empty">{volt.text('arrayinspector.not_array')}</div>}
                {data?.found && data.length === 0 && <div className="arrayinspector-empty">{volt.text('arrayinspector.empty')}</div>}

                {data?.found && data.length > 0 && (
                    <>
                        <div className="arrayinspector-label">{volt.text('arrayinspector.summary', { filled: data.filled, length: data.length })}</div>
                        <div className="arrayinspector-table">
                            <div className="arrayinspector-row arrayinspector-row--head" style={columns}>
                                <div>{volt.text('arrayinspector.index')}</div>
                                {fields.map((field) => (
                                    <div key={field.id}>{field.name}</div>
                                ))}
                            </div>
                            <ScrollArea height={240}>
                                {data.entries.map((entry) => (
                                    <div key={entry.index} className="arrayinspector-row" style={columns}>
                                        <div>{entry.index}</div>
                                        {fields.map((field, position) => {
                                            const value = entry.filled ? (entry.values[position] ?? '0') : '/';
                                            const isPicked = cell?.index === entry.index && cell.field === field.id;

                                            return data.writable && entry.filled ? (
                                                <div
                                                    key={field.id}
                                                    className={`arrayinspector-cell${isPicked ? ' is-picked' : ''}`}
                                                    role="button"
                                                    tabIndex={0}
                                                    onClick={() => setCell({ index: entry.index, field: field.id, value })}
                                                    onKeyDown={(event) => event.key === 'Enter' && setCell({ index: entry.index, field: field.id, value })}
                                                >
                                                    {value}
                                                </div>
                                            ) : (
                                                <div key={field.id}>{value}</div>
                                            );
                                        })}
                                    </div>
                                ))}
                            </ScrollArea>
                        </div>

                        {cell && (
                            <div className="arrayinspector-owner">
                                <div className="arrayinspector-label">{volt.text('arrayinspector.edit', { index: cell.index })}</div>
                                <Input value={cell.value} maxLength={64} onChange={(value) => setCell({ ...cell, value })} />
                                <Button onClick={() => void save()}>{volt.text('arrayinspector.save')}</Button>
                            </div>
                        )}
                        {!!notice && <div className="arrayinspector-notice">{notice}</div>}

                        <div className="arrayinspector-pager">
                            <Button disabled={data.page <= 1} onClick={() => setPage(data.page - 1)}>
                                {volt.text('arrayinspector.previous')}
                            </Button>
                            <div>{volt.text('arrayinspector.page', { page: data.page, pages: Math.max(1, data.pages) })}</div>
                            <Button disabled={data.page >= data.pages} onClick={() => setPage(data.page + 1)}>
                                {volt.text('arrayinspector.next')}
                            </Button>
                        </div>
                    </>
                )}
            </div>
        </Window>
    );
};
