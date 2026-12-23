import { useState } from 'react';
import { Button, FurniImage, Input, type InventoryFurniTarget, type PluginStore, Text, type VoltPluginApi } from 'volt-plugin-sdk';

/** The most furni that the server part deletes in one go. */
export const MOST_FURNI = 500;

interface DeleteProps {
    volt: VoltPluginApi;
    furni: InventoryFurniTarget;
    /** How many of the stack are still in the inventory. */
    owned: number;
    busy: PluginStore<boolean>;
    remove(amount: number): void;
    cancel(): void;
}

/** The amount is a whole number from 1 to the most that may go at once. Anything else in the field becomes the nearest of these. */
const clamp = (value: number, most: number) => Math.min(most, Math.max(1, Number.isFinite(value) ? Math.trunc(value) : 1));

/** One stack of the inventory: how many of it to delete, with a warning that deleted furni do not come back. */
export const DeleteContent = ({ volt, furni, owned, busy, remove, cancel }: DeleteProps) => {
    const most = Math.max(1, Math.min(owned, MOST_FURNI));
    const [typed, setTyped] = useState('1');
    const amount = clamp(Number.parseInt(typed, 10), most);
    const working = busy.use();
    const set = (value: number) => setTyped(String(clamp(value, most)));

    return (
        <div className="deleteitem">
            <div className="deleteitem__head">
                <div className="deleteitem__image">
                    <FurniImage typeId={furni.typeId} kind={furni.kind} />
                </div>
                <div className="deleteitem__about">
                    <Text bold>{furni.name}</Text>
                    <Text small variant="gray">
                        {volt.text('deleteitem.owned', { count: owned.toLocaleString() })}
                    </Text>
                </div>
            </div>
            {owned > 1 && (
                <div className="deleteitem__amount">
                    <Text small>{volt.text('deleteitem.amount')}</Text>
                    <div className="deleteitem__stepper">
                        <button type="button" className="deleteitem__step" aria-label={volt.text('deleteitem.less')} disabled={working || amount <= 1} onClick={() => set(amount - 1)}>
                            −
                        </button>
                        <Input type="number" value={typed} disabled={working} onChange={setTyped} />
                        <button type="button" className="deleteitem__step" aria-label={volt.text('deleteitem.more')} disabled={working || amount >= most} onClick={() => set(amount + 1)}>
                            +
                        </button>
                        <Button variant="secondary" disabled={working || amount >= most} onClick={() => set(most)}>
                            {volt.text('deleteitem.max')}
                        </Button>
                    </div>
                    {owned > MOST_FURNI && (
                        <Text small variant="gray">
                            {volt.text('deleteitem.limit', { count: MOST_FURNI.toLocaleString() })}
                        </Text>
                    )}
                </div>
            )}
            <Text small variant="danger">
                {volt.text('deleteitem.warning')}
            </Text>
            <div className="deleteitem__actions">
                <Button variant="secondary" disabled={working} onClick={cancel}>
                    {volt.text('deleteitem.cancel')}
                </Button>
                <Button variant="danger" disabled={working || owned === 0} onClick={() => remove(amount)}>
                    {volt.text('deleteitem.delete')}
                </Button>
            </div>
        </div>
    );
};
