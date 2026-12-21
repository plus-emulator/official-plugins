import { type ReactNode, type SyntheticEvent, useLayoutEffect, useRef, useState } from 'react';
import { BadgeImage, type VoltPluginApi } from 'volt-plugin-sdk';
import type { RewardLine } from './messages.gen';
import { rewardName } from './vote';

interface Size {
    width: number;
    height: number;
}

const even = (size: number) => size + (size % 2);

/** A box of even width and height around a picture, so a centred picture starts on a whole pixel and stays sharp. */
const EvenBox = ({ children }: { children: ReactNode }) => {
    const box = useRef<HTMLDivElement>(null);

    useLayoutEffect(() => {
        const element = box.current;
        const picture = element?.firstElementChild;

        if (!element || !(picture instanceof HTMLElement)) return;

        const fit = () => {
            element.style.width = `${even(picture.offsetWidth)}px`;
            element.style.height = `${even(picture.offsetHeight)}px`;
        };
        const observer = new ResizeObserver(fit);

        fit();
        observer.observe(picture);

        return () => observer.disconnect();
    }, []);

    return (
        <div className="habboretros-pixel-box" ref={box}>
            {children}
        </div>
    );
};

/** Pixel art stays sharp only at a whole factor. The factor is the largest that keeps the picture inside `room`. */
const wholeFactor = (picture: Size, room: number, largest: number) =>
    Math.max(1, Math.min(largest, Math.floor(room / picture.width), Math.floor(room / picture.height)));

const PixelPicture = ({ src, room, largest }: { src: string; room: number; largest: number }) => {
    const [loaded, setLoaded] = useState<({ src: string } & Size) | null>(null);
    const size = loaded?.src === src ? loaded : null;
    const factor = size ? wholeFactor(size, room, largest) : 1;
    const onLoad = (event: SyntheticEvent<HTMLImageElement>) => setLoaded({ src, width: event.currentTarget.naturalWidth, height: event.currentTarget.naturalHeight });

    if (!src) return null;

    return (
        <EvenBox>
            <img src={src} alt="" draggable={false} onLoad={onLoad} style={size ? { width: size.width * factor, height: size.height * factor } : { visibility: 'hidden' }} />
        </EvenBox>
    );
};

const BADGE = 40;

/** The small catalogue icon of a furni, as large as `room` allows at a whole factor. */
export const FurniIcon = ({ volt, typeId, wall, room }: { volt: VoltPluginApi; typeId: number; wall: boolean; room: number }) => (
    <PixelPicture src={volt.gameData.furni(typeId, wall ? 'wall' : 'floor')?.iconUrl ?? ''} room={room} largest={2} />
);

/** The picture of a reward, as large as `room` allows at a whole factor. */
export const RewardArt = ({ volt, reward, room }: { volt: VoltPluginApi; reward: RewardLine; room: number }) => {
    switch (reward.kind) {
        case 'Currency':
            return <PixelPicture src={volt.gameData.currency(reward.currency).iconUrl} room={room} largest={4} />;
        case 'Furni':
            return <FurniIcon volt={volt} typeId={reward.furniClientId} wall={reward.wallFurni} room={room} />;
        case 'Badge':
            return (
                <EvenBox>
                    <BadgeImage code={reward.badge} scale={wholeFactor({ width: BADGE, height: BADGE }, room, 2)} />
                </EvenBox>
            );
        case 'Effect':
            return <PixelPicture src={volt.asset('img/effect.png')} room={room} largest={3} />;
    }
};

/** The label under a reward picture: the amount of a currency, else the name. */
const label = (volt: VoltPluginApi, reward: RewardLine) => (reward.kind === 'Currency' ? reward.amount.toLocaleString() : rewardName(volt, reward));

/** A reward as a tile with a large picture. `bonus` gives it the look of a streak bonus. */
export const RewardTile = ({ volt, reward, bonus, room = 56 }: { volt: VoltPluginApi; reward: RewardLine; bonus?: boolean; room?: number }) => (
    <div className="habboretros-reward" data-kind={reward.kind} data-bonus={bonus || undefined} title={rewardName(volt, reward)}>
        <div className="habboretros-reward__art" style={{ height: room }}>
            <RewardArt volt={volt} reward={reward} room={room} />
        </div>
        <div className="habboretros-reward__label" data-amount={reward.kind === 'Currency' || undefined}>
            {label(volt, reward)}
        </div>
    </div>
);
