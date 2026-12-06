import { definePlugin } from 'volt-plugin-sdk';
import { BuildWindow, type Tool } from './BuildWindow';
import { type BuildResult, messages, type SelectionMessage } from './messages.gen';
import './style.css';

const WINDOW = 'buildtool.main';

export default definePlugin({
    activate(volt) {
        const selection = volt.store<SelectionMessage>({ count: 0, limit: 0, canUndo: false, canRedo: false, furni: [] });
        const status = volt.store<string>('');
        const busy = volt.store(false);
        const clickSelects = volt.store(true);

        const report = (action: string, answer: BuildResult) => {
            if (!answer.ok) return volt.text(`buildtool.error.${answer.error ?? 'failed'}`);

            // The count in the window shows what a click or a clear did.
            if (action === 'select' || action === 'clear' || action === 'select_area') return '';

            const { done = 0, failed = 0 } = answer;
            const text = volt.text(`buildtool.done.${action}`, { done });

            return failed > 0 ? `${text} ${volt.text('buildtool.done.failed', { failed })}` : text;
        };

        // The server part sends the new selection before its answer.
        const run = async (action: string, send: () => Promise<BuildResult>) => {
            if (busy.get()) return;

            busy.set(true);

            try {
                status.set(report(action, await send()));
            } catch {
                status.set(volt.text('buildtool.error.no_answer'));
            } finally {
                busy.set(false);
            }
        };

        const tool: Tool = {
            selectArea: (area) => run('select_area', () => volt.messages.request(messages.selectArea, area)),
            grow: (how) => run('grow', () => volt.messages.request(messages.grow, { how })),
            clear: () => run('clear', () => volt.messages.request(messages.clear, {})),
            move: (direction) => run('move', () => volt.messages.request(messages.move, { direction })),
            copy: (direction) => run('copy', () => volt.messages.request(messages.copy, { direction })),
            setHeight: (height) => run('change', () => volt.messages.request(messages.height, { height })),
            raise: (by) => run('change', () => volt.messages.request(messages.raise, { by })),
            setState: (state) => run('change', () => volt.messages.request(messages.state, { state })),
            rotate: (rotation) => run('change', () => volt.messages.request(messages.rotate, { rotation })),
            pickUp: async () => {
                const count = selection.get().count;
                const sure = await volt.dialogs.confirm({
                    title: volt.text('buildtool.pick_up'),
                    message: volt.text('buildtool.pick_up.confirm', { count }),
                    confirmText: volt.text('buildtool.pick_up')
                });

                if (sure) await run('pick_up', () => volt.messages.request(messages.pickUp, {}));
            },
            undo: () => run('undo', () => volt.messages.request(messages.undo, {})),
            redo: () => run('redo', () => volt.messages.request(messages.redo, {}))
        };

        volt.messages.on(messages.selection, (body) => selection.set(body));

        volt.events.on('room.left', () => status.set(''));

        volt.events.on('furni.clicked', (furni) => {
            if (furni.kind !== 'floor' || !volt.windows.isOpen(WINDOW) || !clickSelects.get()) return;

            void run('select', () => volt.messages.request(messages.select, { furni: furni.id }));
        });

        volt.windows.register(WINDOW, () => <BuildWindow volt={volt} selection={selection} status={status} busy={busy} clickSelects={clickSelects} tool={tool} />);
        volt.roomTools.add({ id: 'buildtool.tool', icon: volt.asset('img/icon.png'), label: 'buildtool.title', onClick: () => volt.windows.toggle(WINDOW) });
        volt.links.register('buildtool/open', () => volt.windows.open(WINDOW));
    }
});
