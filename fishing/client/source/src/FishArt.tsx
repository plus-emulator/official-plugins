import { useId } from 'react';
import { colorsOf } from './fish';
import type { FishPattern, FishShape, FishView } from './messages.gen';

interface ShapeArt {
    body: string;
    tail: string;
    fins: string[];
    belly: { cx: number; cy: number; rx: number; ry: number };
    eyes: { x: number; y: number; r: number }[];
    gill?: string;
}

/** Every fish faces right in a box of 64 x 40. */
const SHAPES: Record<FishShape, ShapeArt> = {
    Slim: {
        body: 'M10 20C14 11 30 8 44 11C52 13 57 17 58 20C57 23 52 27 44 29C30 32 14 29 10 20Z',
        tail: 'M13 20L2 9C5 15 5 25 2 31Z',
        fins: ['M26 10.5C29 4 38 4 42 11Z', 'M29 28.5C32 34 36 34 38 28Z'],
        belly: { cx: 35, cy: 27, rx: 22, ry: 6 },
        eyes: [{ x: 51, y: 18, r: 2.2 }],
        gill: 'M46 13.5C43.5 18 43.5 22 46 26.5'
    },
    Round: {
        body: 'M12 20C14 7 34 3 46 9C54 13 58 17 58 20C58 24 54 28 46 31C34 37 14 33 12 20Z',
        tail: 'M15 20C9 12 5 9 2 8C5 14 5 26 2 32C5 31 9 28 15 20Z',
        fins: ['M23 8.5C27 1 40 1 44 8.5Z', 'M27 32.5C30 38.5 36 38.5 38 31.5Z'],
        belly: { cx: 36, cy: 29.5, rx: 20, ry: 7 },
        eyes: [{ x: 50, y: 17, r: 2.4 }],
        gill: 'M44 11C41 17 41 24 44 29'
    },
    Long: {
        body: 'M8 20C12 15 26 13 44 14C54 15 60 18 62 20C60 22 54 24 44 25C26 26 12 25 8 20Z',
        tail: 'M10 20L1 12L4 20L1 28Z',
        fins: ['M13 15.5C15 10 21 10 24 14.5Z', 'M15 24.5C17 30 21 30 24 25Z'],
        belly: { cx: 37, cy: 24, rx: 25, ry: 3.4 },
        eyes: [{ x: 54, y: 18.4, r: 1.8 }],
        gill: 'M47 15.5C45.5 18.5 45.5 21.5 47 24.5'
    },
    Eel: {
        body: 'M3 25C9 15 16 14 22 19C28 25 34 26 40 21C46 15 52 14 58 16.5C62.5 18.5 62.5 22.5 58 23.5C52 25 47 22.5 42 26C35 31 27 31 20 26C15 22.5 10 23 5 28Z',
        tail: 'M3 25L1 27.5L5 28Z',
        fins: ['M8 19C14 11 20 12 24 17C29 22 34 22 39 17C44 12.5 50 12 54 13.5C49 13.5 45 15 41 19C35 25 28 25 22 20.5C17 16.5 12 17 8 19Z'],
        belly: { cx: 50, cy: 23.5, rx: 9, ry: 2 },
        eyes: [{ x: 56, y: 18.6, r: 1.6 }]
    },
    Flat: {
        body: 'M14 20C22 2 38 0 50 14C54 17 56 19 56 20C56 21 54 23 50 26C38 40 22 38 14 20Z',
        tail: 'M16 19.2L1 19.6L1 20.4L16 20.8Z',
        fins: ['M20 20C24 14 26 14 30 20C26 26 24 26 20 20Z'],
        belly: { cx: 36, cy: 20, rx: 13, ry: 8 },
        eyes: [
            { x: 47, y: 15.5, r: 1.5 },
            { x: 47, y: 24.5, r: 1.5 }
        ]
    }
};

/** The marks of each pattern, drawn inside the body. */
const PATTERNS: Record<Exclude<FishPattern, 'Plain' | 'Glow'>, (shape: FishShape) => string> = {
    Stripes: (shape) => (shape === 'Long' ? 'M22 12h3v16h-3zM32 12h3v16h-3zM42 12h3v16h-3z' : 'M24 4h3.5v34h-3.5zM33 4h3.5v34h-3.5zM42 4h3v34h-3z'),
    Spots: () =>
        'M26 15a2 2 0 1 0 4 0a2 2 0 1 0-4 0zM35 12a1.6 1.6 0 1 0 3.2 0a1.6 1.6 0 1 0-3.2 0zM40 19a2.2 2.2 0 1 0 4.4 0a2.2 2.2 0 1 0-4.4 0zM30 22a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0-3 0zM21 19a1.4 1.4 0 1 0 2.8 0a1.4 1.4 0 1 0-2.8 0zM46 14a1.2 1.2 0 1 0 2.4 0a1.2 1.2 0 1 0-2.4 0z',
    Scales: () =>
        'M18 14q3 3 6 0M24 14q3 3 6 0M30 14q3 3 6 0M36 14q3 3 6 0M21 19q3 3 6 0M27 19q3 3 6 0M33 19q3 3 6 0M39 19q3 3 6 0M18 24q3 3 6 0M24 24q3 3 6 0M30 24q3 3 6 0M36 24q3 3 6 0'
};

interface FishArtProps {
    fish: Pick<FishView, 'shape' | 'pattern' | 'colors' | 'image' | 'name'>;
    /** The width in pixels. The height follows. */
    size?: number;
    /** Draws only the outline of the fish in one colour, for fish the player has not met yet and for the fish under water. */
    shadow?: boolean;
    className?: string;
}

/** A fish, drawn from the shape, the pattern and the three colours that the owner gives it. A picture of the owner wins. */
export const FishArt = ({ fish, size = 64, shadow = false, className }: FishArtProps) => {
    const id = useId().replace(/:/g, '');
    const art = SHAPES[fish.shape] ?? SHAPES.Slim;
    const height = Math.round((size * 40) / 64);
    const classes = ['fishing-art', shadow ? 'fishing-art--shadow' : '', !shadow && fish.pattern === 'Glow' ? 'fishing-art--glow' : '', className ?? ''].filter(Boolean).join(' ');

    if (fish.image && !shadow) return <img className={classes} src={fish.image} alt={fish.name} width={size} height={height} draggable={false} />;

    if (shadow) {
        return (
            <svg className={classes} width={size} height={height} viewBox="0 0 64 40" aria-hidden="true">
                <path d={art.tail} />
                {art.fins.map((fin) => (
                    <path key={fin} d={fin} />
                ))}
                <path d={art.body} />
            </svg>
        );
    }

    const { body, fin, belly } = colorsOf(fish);
    const marks = fish.pattern === 'Plain' || fish.pattern === 'Glow' ? null : PATTERNS[fish.pattern]?.(fish.shape);

    return (
        <svg className={classes} width={size} height={height} viewBox="0 0 64 40" role="img" aria-label={fish.name}>
            <defs>
                <clipPath id={`${id}b`}>
                    <path d={art.body} />
                </clipPath>
                <linearGradient id={`${id}l`} x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0" stopColor="#ffffff" stopOpacity="0.45" />
                    <stop offset="0.45" stopColor="#ffffff" stopOpacity="0" />
                    <stop offset="1" stopColor="#000000" stopOpacity="0.22" />
                </linearGradient>
            </defs>
            <g className="fishing-art__fins" fill={fin}>
                <path d={art.tail} />
                {art.fins.map((path) => (
                    <path key={path} d={path} />
                ))}
            </g>
            <path className="fishing-art__body" d={art.body} fill={body} />
            <g clipPath={`url(#${id}b)`}>
                <ellipse cx={art.belly.cx} cy={art.belly.cy} rx={art.belly.rx} ry={art.belly.ry} fill={belly} />
                {marks &&
                    (fish.pattern === 'Scales' ? (
                        <path d={marks} fill="none" stroke={fin} strokeWidth="1" strokeOpacity="0.55" />
                    ) : (
                        <path d={marks} fill={fin} fillOpacity="0.62" />
                    ))}
                <rect x="0" y="0" width="64" height="40" fill={`url(#${id}l)`} />
            </g>
            {art.gill && <path d={art.gill} fill="none" stroke={fin} strokeWidth="1" strokeLinecap="round" strokeOpacity="0.8" />}
            <path className="fishing-art__edge" d={art.body} fill="none" />
            {art.eyes.map((eye) => (
                <g key={`${eye.x}:${eye.y}`}>
                    <circle cx={eye.x} cy={eye.y} r={eye.r} fill="#ffffff" />
                    <circle cx={eye.x + eye.r * 0.25} cy={eye.y} r={eye.r * 0.55} fill="#16181d" />
                </g>
            ))}
        </svg>
    );
};
