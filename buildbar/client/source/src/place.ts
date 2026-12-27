import { type PointerEvent, type RefObject, useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { VoltPluginApi } from 'volt-plugin-sdk';

interface Point {
    readonly x: number;
    readonly y: number;
}

const EDGE = 4;
const ABOVE_CHAT = 12;
const BOTTOM_WITHOUT_CHAT = 120;
const LOOK_MS = 1000;

const same = (a: Point | null, b: Point) => a !== null && Math.abs(a.x - b.x) < 1 && Math.abs(a.y - b.y) < 1;

const inside = ({ x, y }: Point, width: number, height: number): Point => ({
    x: Math.round(Math.max(EDGE, Math.min(x, window.innerWidth - width - EDGE))),
    y: Math.round(Math.max(EDGE, Math.min(y, window.innerHeight - height - EDGE)))
});

/** The place of the bar: above the chat field until the player drags it somewhere else. A double click puts it back. */
export const usePlace = (volt: VoltPluginApi, bar: RefObject<HTMLDivElement | null>) => {
    const [dragged, setDragged] = useState<Point | null>(() => volt.storage.get<Point | null>('place', null));
    const [place, setPlace] = useState<Point | null>(null);
    const grab = useRef<Point | null>(null);

    const measure = useCallback(() => {
        const box = bar.current?.getBoundingClientRect();

        if (!box) return;

        // The chat field stands at another height in each theme and on a phone, so the bar looks where it is.
        const chat = document.querySelector('[data-volt-part="chat-field"]')?.getBoundingClientRect();
        const home = {
            x: (chat?.width ? chat.left + chat.width / 2 : window.innerWidth / 2) - box.width / 2,
            y: (chat?.height ? chat.top - ABOVE_CHAT : window.innerHeight - BOTTOM_WITHOUT_CHAT) - box.height
        };
        // The walk stick of a phone stands above the chat field too.
        const stick = document.querySelector('.volt-walk-stick')?.getBoundingClientRect();

        if (stick?.height && stick.right > home.x && stick.top < home.y + box.height) home.y = stick.top - ABOVE_CHAT - box.height;

        const next = inside(dragged ?? home, box.width, box.height);

        setPlace((now) => (same(now, next) ? now : next));
    }, [bar, dragged]);

    useLayoutEffect(measure);

    useEffect(() => {
        const timer = setInterval(measure, LOOK_MS);

        window.addEventListener('resize', measure);

        return () => {
            clearInterval(timer);
            window.removeEventListener('resize', measure);
        };
    }, [measure]);

    return {
        place,
        grip: {
            onPointerDown: (event: PointerEvent<HTMLElement>) => {
                if (event.button !== 0 || !place) return;

                event.currentTarget.setPointerCapture(event.pointerId);
                grab.current = { x: event.clientX - place.x, y: event.clientY - place.y };
            },
            onPointerMove: (event: PointerEvent<HTMLElement>) => {
                if (grab.current) setDragged({ x: event.clientX - grab.current.x, y: event.clientY - grab.current.y });
            },
            onLostPointerCapture: () => {
                if (grab.current && dragged && place) volt.storage.set('place', place);

                grab.current = null;
            },
            onDoubleClick: () => {
                volt.storage.remove('place');
                setDragged(null);
            }
        }
    };
};
