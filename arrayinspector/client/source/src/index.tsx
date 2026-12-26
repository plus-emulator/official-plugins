import { definePlugin, type WiredVariableTarget } from 'volt-plugin-sdk';
import { InspectorWindow } from './InspectorWindow';
import './style.css';

const WINDOW = 'arrayinspector.main';

export default definePlugin({
    activate(volt) {
        const variable = volt.store<WiredVariableTarget | null>(null);

        volt.windows.register(WINDOW, () => <InspectorWindow volt={volt} variable={variable} />);
        volt.menus.add({
            id: 'arrayinspector.open',
            menu: 'wired-variable',
            label: 'arrayinspector.open',
            onClick: (target) => {
                variable.set(target);
                volt.windows.open(WINDOW);
            }
        });
        // The variable belongs to the room.
        volt.events.on('room.left', () => volt.windows.close(WINDOW));
    }
});
