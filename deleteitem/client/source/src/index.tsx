import { definePlugin, type InventoryFurniTarget, type InventoryState, Window } from 'volt-plugin-sdk';
import { DeleteContent } from './DeleteWindow';
import { messages } from './messages.gen';
import './style.css';

const WINDOW = 'deleteitem.window';

/** The client part of Delete Item. The server part checks that every furni is in the player's own inventory and deletes it. */
export default definePlugin({
    activate(volt) {
        const stack = volt.store<InventoryFurniTarget | null>(null);
        const busy = volt.store(false);
        const allowed = volt.store(false);

        volt.messages.on(messages.access, (access) => allowed.set(access.allowed));

        /** The furni of the stack that are still in the inventory. The inventory can change while the window is open. */
        const owned = (furni: InventoryFurniTarget, inventory: InventoryState) => {
            const present = new Set(inventory.furni.filter((entry) => entry.typeId === furni.typeId && entry.kind === furni.kind).flatMap((entry) => entry.itemIds));

            return furni.itemIds.filter((id) => present.has(id));
        };

        const errorText = (code: string) => {
            const key = `deleteitem.error.${code}`;

            return volt.text(key) === key ? volt.text('deleteitem.error.refused') : volt.text(key);
        };

        const remove = async (furni: InventoryFurniTarget, amount: number) => {
            if (busy.get()) return;

            busy.set(true);

            try {
                const values = { count: amount.toLocaleString(), name: furni.name };

                if (!(await volt.dialogs.confirm({ title: volt.text('deleteitem.title'), message: volt.text('deleteitem.confirm', values), confirmText: volt.text('deleteitem.delete'), danger: true })))
                    return;

                const left = owned(furni, volt.state.inventory.get());

                if (left.length < amount) {
                    await volt.dialogs.alert({ title: volt.text('deleteitem.title'), message: errorText('refused') });
                    return;
                }

                // The last furni of a stack are the ones the inventory places first, so the first ones stay.
                const answer = await volt.messages.request(messages.delete, { furni: left.slice(-amount) });

                if (!answer.ok) {
                    await volt.dialogs.alert({ title: volt.text('deleteitem.title'), message: errorText(answer.error) });
                    return;
                }

                volt.windows.close(WINDOW);
                volt.notifications.bubble({ message: volt.text('deleteitem.done', { count: answer.deleted.toLocaleString(), name: furni.name }) });
            } catch {
                await volt.dialogs.alert({ title: volt.text('deleteitem.title'), message: volt.text('deleteitem.error.no_answer') });
            } finally {
                busy.set(false);
            }
        };

        volt.windows.register(WINDOW, () => {
            const furni = stack.use();
            const inventory = volt.state.inventory.use();
            const count = furni ? owned(furni, inventory).length : 0;

            return (
                <Window title={volt.text('deleteitem.title')} width={300}>
                    {furni && (
                        <DeleteContent
                            key={furni.itemIds.join(',')}
                            owned={count}
                            volt={volt}
                            furni={furni}
                            busy={busy}
                            remove={(amount) => void remove(furni, amount)}
                            cancel={() => volt.windows.close(WINDOW)}
                        />
                    )}
                </Window>
            );
        });

        volt.menus.add({
            id: 'deleteitem.delete',
            menu: 'inventory-furni',
            label: 'deleteitem.action',
            isVisible: (furni) => allowed.get() && furni.itemIds.length > 0,
            onClick: (furni) => {
                if (busy.get()) return;

                stack.set(furni);
                volt.windows.open(WINDOW);
            }
        });
    }
});
