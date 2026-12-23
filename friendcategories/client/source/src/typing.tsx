import { useEffect, useRef } from 'react';
import type { PluginStore, VoltPluginApi } from 'volt-plugin-sdk';

export type Typers = ReadonlyMap<number, { name: string; until: number }>;

/** A friend who types on sends a new notice this often, so the notice of the other side does not run out. */
const RESEND_MS = 4000;

export interface TypingSender {
    /** Tells the friend whether the player types now. It sends only a change, or a reminder while the player keeps typing. */
    update(friendId: number, typing: boolean): void;
}

export const typingSender = (
    send: (friendId: number, typing: boolean) => void,
    after: (ms: number, callback: () => void) => unknown
): TypingSender => {
    let current: { friendId: number; sentAt: number } | null = null;

    const stop = () => {
        if (current) send(current.friendId, false);

        current = null;
    };

    return {
        update(friendId, typing) {
            if (current && current.friendId !== friendId) stop();

            if (!typing) {
                stop();
                return;
            }

            if (current && Date.now() - current.sentAt < RESEND_MS) return;

            current = { friendId, sentAt: Date.now() };
            send(friendId, true);
            // Without a new key in this time the player stopped typing.
            after(RESEND_MS * 2, () => {
                if (current?.friendId === friendId && Date.now() - current.sentAt >= RESEND_MS * 2) stop();
            });
        }
    };
};

interface TypingLineProps {
    volt: VoltPluginApi;
    typers: PluginStore<Typers>;
    friendId: number;
    text: string;
    send: TypingSender;
}

/** Above the message field: tells the friend while the player types, and shows when the friend types. */
export const TypingLine = ({ volt, typers, friendId, text, send }: TypingLineProps) => {
    const typer = typers.use().get(friendId);

    const seen = useRef({ friendId, text });

    useEffect(() => {
        const before = seen.current;
        seen.current = { friendId, text };

        // The console keeps the text when the player picks another friend. That is not typing.
        if (before.friendId === friendId && before.text !== text) send.update(friendId, text.trim().length > 0);
    }, [send, friendId, text]);

    useEffect(() => () => send.update(friendId, false), [send, friendId]);

    if (!typer) return null;

    return (
        <div className="friendcategories-typing" role="status">
            {volt.text('friendcategories.typing', { name: typer.name })}
        </div>
    );
};
