import { definePlugin, type InventoryFurniTarget, Window } from 'volt-plugin-sdk';
import { DeleteContent } from './DeleteWindow';
import { messages } from './messages.gen';
import './style.css';

const WINDOW = 'deleteitem.window';

/** The client part of Delete Item. The server part checks that every furni is in the player's own inventory and deletes it. */
export default definePlugin({
    activate(volt) {
        const stack = volt.store<InventoryFurniTarget | null>(null);
        const busy = volt.store(false);

        const errorText = (code: string) => {
            const key = `deleteitem.error.${code}`;

            return volt.text(key) === key ? volt.text('deleteitem.error.refused') : volt.text(key);
        };

        const remove = async (furni: InventoryFurniTarget, amount: number) => {
            if (busy.get()) return;

            const values = { count: amount.toLocaleString(), name: furni.name };

            if (!(await volt.dialogs.confirm({ title: volt.text('deleteitem.title'), message: volt.text('deleteitem.confirm', values), confirmText: volt.text('deleteitem.delete'), danger: true })))
                return;

            busy.set(true);

            try {
                // The last furni of a stack are the ones the inventory places first, so the first ones stay.
                const answer = await volt.messages.request(messages.delete, { furni: furni.itemIds.slice(-amount) });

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

            return (
                <Window title={volt.text('deleteitem.title')} width={300}>
                    {furni && (
                        <DeleteContent
                            key={furni.itemIds.join(',')}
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
            isVisible: (furni) => furni.itemIds.length > 0,
            onClick: (furni) => {
                stack.set(furni);
                volt.windows.open(WINDOW);
            }
        });
    }
});
