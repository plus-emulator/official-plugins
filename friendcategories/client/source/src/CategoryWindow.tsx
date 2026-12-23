import { useEffect, useRef, useState } from 'react';
import { Button, Input } from 'volt-plugin-sdk';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';
import { type CategoriesAnswer, messages } from './messages.gen';

/** The friend whose menu opened the window. `run` changes on each open, so the window asks again. */
export interface Opened {
    friendId: number;
    friendName: string;
    run: number;
}

interface CategoryWindowProps {
    volt: VoltPluginApi;
    opened: PluginStore<Opened | null>;
}

export const CategoryWindow = ({ volt, opened }: CategoryWindowProps) => {
    const friend = opened.use();
    const [answered, setAnswered] = useState<{ friendId: number; answer: CategoriesAnswer } | null>(null);
    const answer = answered?.answer ?? null;
    const asked = useRef(0);
    const [error, setError] = useState('');
    const [busy, setBusy] = useState(false);
    const [newName, setNewName] = useState('');
    const [editing, setEditing] = useState<{ id: number; name: string } | null>(null);
    const friendId = friend?.friendId ?? 0;

    const errorText = (code: string) => {
        const key = `friendcategories.error.${code}`;

        return volt.text(key) === key ? volt.text('friendcategories.error.other') : volt.text(key);
    };

    /** Asks for the friend of the window. An answer that comes after a newer question is dropped. */
    const ask = async (send: (friend: number) => Promise<CategoriesAnswer>) => {
        const run = ++asked.current;
        const askedFor = opened.get()?.friendId ?? 0;

        setBusy(true);

        try {
            const next = await send(askedFor);

            if (run === asked.current) {
                setAnswered({ friendId: askedFor, answer: next });
                setError(next.error ? errorText(next.error) : '');
            }

            return next.error === '';
        } catch {
            if (run === asked.current) setError(volt.text('friendcategories.error.other'));

            return false;
        } finally {
            if (run === asked.current) setBusy(false);
        }
    };

    useEffect(() => {
        void ask((friend) => volt.messages.request(messages.list, { friend }));
        // The window asks again each time a friend menu opens it.
    }, [friendId, friend?.run]);

    const add = async () => {
        if (await ask((friend) => volt.messages.request(messages.add, { name: newName, friend }))) setNewName('');
    };

    const rename = async () => {
        if (editing && (await ask((friend) => volt.messages.request(messages.rename, { categoryId: editing.id, name: editing.name, friend })))) setEditing(null);
    };

    const remove = async (id: number, name: string) => {
        if (await volt.dialogs.confirm({ message: volt.text('friendcategories.remove_confirm', { name }), danger: true })) {
            await ask((friend) => volt.messages.request(messages.remove, { categoryId: id, friend }));
        }
    };

    const move = (categoryId: number) => ask((friend) => volt.messages.request(messages.move, { friend, categoryId }));

    const categories = answer?.categories ?? [];
    const full = answer !== null && categories.length >= answer.mostCategories;

    return (
        <div className="friendcategories">
            {friend && friendId > 0 && (
                <fieldset className="friendcategories-put" disabled={busy}>
                    <legend>{volt.text('friendcategories.put', { name: friend.friendName })}</legend>
                    {[{ id: 0, name: volt.text('friendcategories.none') }, ...categories].map((category) => (
                        <label key={category.id} className="friendcategories-choice">
                            <input type="radio" name="friendcategories-put" checked={answered?.friendId === friendId && answered.answer.friendCategoryId === category.id} onChange={() => void move(category.id)} />
                            <span>{category.name}</span>
                        </label>
                    ))}
                </fieldset>
            )}

            <div className="friendcategories-heading">
                <span>{volt.text('friendcategories.list')}</span>
                {answer && <span className="friendcategories-count">{volt.text('friendcategories.count', { count: categories.length, most: answer.mostCategories })}</span>}
            </div>

            <ul className="friendcategories-list">
                {answer && categories.length === 0 && <li className="friendcategories-empty">{volt.text('friendcategories.empty')}</li>}
                {categories.map((category) =>
                    editing?.id === category.id ? (
                        <li key={category.id} className="friendcategories-row">
                            <Input value={editing.name} maxLength={answer?.longestName} onChange={(name) => setEditing({ id: category.id, name })} />
                            <Button variant="primary" disabled={busy} onClick={() => void rename()}>
                                {volt.text('friendcategories.save')}
                            </Button>
                            <Button disabled={busy} onClick={() => setEditing(null)}>
                                {volt.text('friendcategories.cancel')}
                            </Button>
                        </li>
                    ) : (
                        <li key={category.id} className="friendcategories-row">
                            <span className="friendcategories-name">{category.name}</span>
                            <Button disabled={busy} onClick={() => setEditing({ id: category.id, name: category.name })}>
                                {volt.text('friendcategories.rename')}
                            </Button>
                            <Button variant="danger" disabled={busy} onClick={() => void remove(category.id, category.name)}>
                                {volt.text('friendcategories.remove')}
                            </Button>
                        </li>
                    )
                )}
            </ul>

            <div className="friendcategories-add">
                <Input value={newName} placeholder={volt.text('friendcategories.new')} maxLength={answer?.longestName} onChange={setNewName} />
                <Button variant="primary" disabled={busy || full || newName.trim() === ''} onClick={() => void add()}>
                    {friendId > 0 ? volt.text('friendcategories.add_for', { name: friend?.friendName ?? '' }) : volt.text('friendcategories.add')}
                </Button>
            </div>

            {error && (
                <div className="friendcategories-error" role="alert">
                    {error}
                </div>
            )}
        </div>
    );
};
