import type { CSSProperties } from 'react';
import { isFurniName, useFurniPicture } from './furni';
import type { FishView } from './messages.gen';
import { FLOAT_SIZE, floatSprite, sizeOf, spriteOf } from './sprites';

interface FishArtProps {
    fish: Pick<FishView, 'shape' | 'pattern' | 'colors' | 'image' | 'name'>;
    /** How many screen pixels one pixel of a drawn fish takes. */
    scale?: number;
    /** The largest width and height of a furni picture. A bigger furni comes in the small room size. */
    box?: number;
    /** One colour for the whole fish: for fish the player has not met yet and for the fish under water. */
    shadow?: string;
    /** Shows a furni twice as big when it still fits in the box. */
    zoom?: boolean;
    className?: string;
    style?: CSSProperties;
}

/**
 * The picture of a fish. The image of the fish can be the item name of a Habbo furni (drawn by the room, just like in the
 * catalogue) or the address of a picture. Without either, or when the hotel lacks the furni, a pixel fish is drawn from the
 * shape, the pattern and the colours.
 */
export const FishArt = ({ fish, scale = 2, box = 96, shadow, zoom = false, className, style }: FishArtProps) => {
    const furni = isFurniName(fish.image);
    const picture = useFurniPicture(furni ? fish.image : '', box, shadow ?? null);
    const classes = ['fishing-art', shadow ? 'fishing-art--shadow' : '', !shadow && fish.pattern === 'Glow' ? 'fishing-art--glow' : '', className ?? ''].filter(Boolean).join(' ');

    if (furni && picture === undefined) return <span className={`${classes} fishing-art--loading`} style={style} />;

    if (picture) {
        const times = zoom && picture.width * 2 <= box && picture.height * 2 <= box ? 2 : 1;

        return (
            <img
                className={`${classes} fishing-art--furni`}
                src={picture.src}
                alt={shadow ? '' : fish.name}
                width={picture.width * times}
                height={picture.height * times}
                style={{ maxWidth: box, maxHeight: box, objectFit: 'contain', ...style }}
                draggable={false}
            />
        );
    }

    const { width, height } = sizeOf(fish.shape);

    if (fish.image && !furni && !shadow) {
        return <img className={classes} src={fish.image} alt={fish.name} style={{ maxWidth: box, maxHeight: box, ...style }} draggable={false} />;
    }

    return (
        <img
            className={classes}
            src={spriteOf(fish, shadow ?? null)}
            alt={shadow ? '' : fish.name}
            width={width * scale}
            height={height * scale}
            style={style}
            draggable={false}
        />
    );
};

export const FloatArt = ({ scale = 2, className }: { scale?: number; className?: string }) => (
    <img className={`fishing-float ${className ?? ''}`} src={floatSprite()} alt="" width={FLOAT_SIZE.width * scale} height={FLOAT_SIZE.height * scale} draggable={false} />
);
