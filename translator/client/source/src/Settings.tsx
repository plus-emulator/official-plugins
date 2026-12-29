import { type KeyboardEvent, useEffect, useRef, useState } from 'react';
import { Checkbox, Input, LoadingSpinner, ScrollArea } from 'volt-plugin-sdk';
import { languageName } from './languages';
import type { PickMessage, StateMessage } from './messages.gen';
import type { Words } from './words';

/** With fewer languages the whole list is in view, so a search field only takes room. */
const SEARCH_FROM = 12;

/** The list shows whole rows only, so that no row is cut. */
const listSize = () => {
    const touch = matchMedia('(pointer: coarse)').matches;
    const row = touch ? 40 : 27;
    const rows = touch ? Math.max(5, Math.floor((window.innerHeight * 0.5) / row)) : SEARCH_FROM - 1;

    return { row, most: row * rows };
};

interface SettingsProps {
    state: StateMessage | null;
    picking: PickMessage | null;
    say: Words['say'];
    pick(change: Partial<PickMessage>): void;
}

const plain = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();

const describe = (code: string, readerLanguage: string) => {
    const ownName = languageName(code, code);
    const name = languageName(code, readerLanguage);

    return { code, ownName, name: name === ownName ? '' : name, searchText: plain(`${ownName} ${name} ${code}`) };
};

export const Settings = ({ state, picking, say, pick }: SettingsProps) => {
    const [search, setSearch] = useState('');
    const formRef = useRef<HTMLDivElement>(null);
    const language = picking?.language ?? state?.language ?? '';
    const isReady = state !== null;

    const rows = () => Array.from(formRef.current?.querySelectorAll<HTMLInputElement>('.translator-row input') ?? []);

    useEffect(() => {
        rows()
            .find((row) => row.checked)
            ?.closest('.translator-row')
            ?.scrollIntoView({ block: 'center' });
    }, [isReady]);

    if (!state) return <LoadingSpinner />;

    const { mode, languages } = state;

    if (mode === 'Off' || !languages.length) return <div className="translator translator-off">{say('translator.off')}</div>;

    const listed = languages
        .map((code) => describe(code, state.language))
        .sort((a, b) => a.ownName.localeCompare(b.ownName))
        .filter(({ searchText }) => searchText.includes(plain(search.trim())));
    const hasSearch = languages.length >= SEARCH_FROM;
    const { row: rowHeight, most } = listSize();
    const height = Math.max(1, listed.length) * rowHeight;

    // The arrow keys only move the focus. A pick costs a message and a new drawing of the hotel, so it needs Space, Enter or a click.
    const onKeyDown = (event: KeyboardEvent) => {
        if (event.defaultPrevented) return;

        const all = rows();
        const at = all.indexOf(event.target as HTMLInputElement);
        const target = { ArrowDown: at + 1, ArrowUp: at - 1, Home: at < 0 ? -1 : 0, End: at < 0 ? -1 : all.length - 1 }[event.key];

        if (event.key === 'Enter') {
            const row = all[Math.max(at, 0)];

            if (row && (at >= 0 || search.trim())) pick({ language: row.value });
        } else if (target === undefined) return;
        else if (target === -1 && at === 0) formRef.current?.querySelector<HTMLInputElement>('.translator-search input')?.focus();
        else all[target]?.focus();

        event.preventDefault();
    };

    return (
        <div className="translator">
            <div ref={formRef} className="translator-languages" onKeyDown={onKeyDown}>
                <div id="translator-heading" className="translator-heading">
                    {say('translator.language')}
                </div>
                <div className="translator-note">{say(`translator.language.${mode.toLowerCase()}`)}</div>
                {hasSearch && (
                    <label className="translator-search" aria-label={say('translator.search')}>
                        <Input value={search} placeholder={say('translator.search')} maxLength={40} onChange={setSearch} />
                    </label>
                )}
                <div className={`translator-list ${height > most ? 'translator-list--scrolls' : ''}`} role="radiogroup" aria-labelledby="translator-heading">
                    <ScrollArea height={Math.min(most, height)}>
                        {listed.map(({ code, ownName, name }) => (
                            <label key={code} className="translator-row" style={{ height: rowHeight }}>
                                <input type="radio" name="translator-language" value={code} checked={code === language} onChange={() => pick({ language: code })} />
                                <div className="translator-name" lang={code} dir="auto">
                                    {ownName}
                                </div>
                                <div className="translator-other-name">{name}</div>
                                <svg className="translator-mark" viewBox="0 0 12 12" aria-hidden="true">
                                    <path d="M2 6.5 5 9.5 10 3" />
                                </svg>
                            </label>
                        ))}
                        {!listed.length && <div className="translator-none" style={{ height: rowHeight }}>{say('translator.search.none')}</div>}
                    </ScrollArea>
                </div>
            </div>
            {mode !== 'Ui' && (
                <div className="translator-chat">
                    <Checkbox checked={picking?.chat ?? state.chat} label={say('translator.chat')} onChange={(chat) => pick({ chat })} />
                    <div className="translator-note translator-note--mouse">{say('translator.original.mouse')}</div>
                    <div className="translator-note translator-note--touch">{say('translator.original.touch')}</div>
                </div>
            )}
        </div>
    );
};
