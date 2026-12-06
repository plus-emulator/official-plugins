import { useEffect, useLayoutEffect, useRef } from 'react';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { freshState, type ListState, listView, usageHint } from './commands';
import type { CommandView } from './messages.gen';

const LIST_ID = 'commandlist-options';
const optionId = (name: string) => `commandlist-option-${name}`;

interface CommandListProps {
    volt: VoltPluginApi;
    commands: PluginStore<readonly CommandView[]>;
    state: PluginStore<ListState>;
    refresh(): void;
    pick(command: CommandView): void;
    highlight(text: string, name: string): void;
}

/** The list above the chat field. The chat field keeps the focus: it is the combobox, and this is its listbox. */
export const CommandList = ({ volt, commands, state, refresh, pick, highlight }: CommandListProps) => {
    const { text, focused } = volt.chat.field.use();
    const view = listView(text, focused, commands.use(), state.use());
    const activeName = view.open ? view.options[view.active].name : '';
    const startsCommand = text.startsWith(':');
    const listRef = useRef<HTMLDivElement>(null);

    useEffect(() => {
        if (startsCommand) refresh();
    }, [startsCommand, refresh]);

    useEffect(() => {
        if (state.get().text !== text) state.set(freshState(text));
    }, [state, text]);

    useEffect(() => volt.chat.field.setPopup(activeName ? { listId: LIST_ID, activeId: optionId(activeName) } : null), [volt, activeName]);

    useEffect(() => () => volt.chat.field.setPopup(null), [volt]);

    useLayoutEffect(() => {
        const list = listRef.current;
        const option = activeName ? document.getElementById(optionId(activeName)) : null;

        if (!list || !option) return;

        if (option.offsetTop < list.scrollTop) list.scrollTop = option.offsetTop;
        else if (option.offsetTop + option.offsetHeight > list.scrollTop + list.clientHeight) list.scrollTop = option.offsetTop + option.offsetHeight - list.clientHeight;
    }, [activeName]);

    const count = view.options.length;

    return (
        <>
            <div className="commandlist-hidden" role="status">
                {view.open ? (count === 1 ? volt.text('commandlist.count.one') : volt.text('commandlist.count', { count })) : ''}
            </div>
            {view.open && (
                // A press on the list must not take the focus from the chat field.
                <div ref={listRef} id={LIST_ID} className="commandlist" role="listbox" aria-label={volt.text('commandlist.label')} onPointerDown={(event) => event.preventDefault()}>
                    {view.options.map((command, index) => (
                        <div
                            key={command.name}
                            id={optionId(command.name)}
                            className="commandlist-option"
                            role="option"
                            aria-selected={index === view.active}
                            onMouseMove={() => index !== view.active && highlight(text, command.name)}
                            onClick={() => pick(command)}
                        >
                            <div className="commandlist-line">
                                <span className="commandlist-name">:{command.name}</span>
                                {command.usage && <span className="commandlist-usage">{usageHint(command.usage)}</span>}
                            </div>
                            {command.description && <div className="commandlist-description">{command.description}</div>}
                        </div>
                    ))}
                </div>
            )}
        </>
    );
};
