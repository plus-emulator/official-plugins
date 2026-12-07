import type { CSSProperties } from 'react';
import type { FishView } from './messages.gen';
import { FLOAT_SIZE, floatSprite, sizeOf, spriteOf } from './sprites';

interface FishArtProps {
    fish: Pick<FishView, 'shape' | 'pattern' | 'colors' | 'image' | 'name'>;
    /** How many screen pixels one pixel of the fish takes. */
    scale?: number;
    /** One colour for the whole fish: for fish the player has not met yet and for the fish under water. */
    shadow?: string;
    className?: string;
    style?: CSSProperties;
}

/** A pixel fish from the shape, the pattern and the three colours that the owner gives it. A picture of the owner wins. */
export const FishArt = ({ fish, scale = 2, shadow, className, style }: FishArtProps) => {
    const { width, height } = sizeOf(fish.shape);
    const classes = ['fishing-art', shadow ? 'fishing-art--shadow' : '', !shadow && fish.pattern === 'Glow' ? 'fishing-art--glow' : '', className ?? ''].filter(Boolean).join(' ');

    if (fish.image && !shadow) {
        return <img className={classes} src={fish.image} alt={fish.name} style={{ maxWidth: width * scale, maxHeight: height * scale * 1.4, ...style }} draggable={false} />;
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
