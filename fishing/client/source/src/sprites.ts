import type { FishView } from './messages.gen';

/**
 * Pixel fish in the style of Habbo furni: one dark outline, a light top, a base tone and a shadow tone, no smoothing.
 * Each shape is a mask that looks right. The letters name what a pixel is, the colours of the fish fill them in:
 * o outline, h light, b base, s shadow, w belly, f fin, e eye, p pupil, . nothing.
 */
const MASKS: Record<FishView['shape'], readonly string[]> = {
    Slim: [
        '...........oo.............',
        '.........ooffo............',
        'oo......offffoooooo.......',
        'ofo...oohhhhhhhhhhhhoo....',
        'offo.ohhhhhhhhhhhhhhhhoo..',
        'offfobbbbbbbbbbbbbsbbepbo.',
        'offffbbbbbbbbbbbbbsbbppbbo',
        'offfosbbbbbbbbbbbbsbbbbboo',
        'offo.oswwwwwwwwwwwwwwwwwo.',
        'ofo...oosswwwwwwwwwwssoo..',
        'oo......ooosfffsssooo.....',
        '..........offo............',
        '..........oo..............'
    ],
    Round: [
        '...........oo...........',
        '.........oofo...........',
        '........offffoooooo.....',
        '......oohhhhhhhhhhhoo...',
        'oo...ohhhhhhhhhhhhhhho..',
        'ofo.ohhbbbbbbbbsbepbbho.',
        'offoobbbbbbbbbbsbppbbbbo',
        'offffbbbbbbbbbbbsbbbbboo',
        'offffbbbbbbbbbbbsbbbbbo.',
        'offoosbbbbbbbbbsbbbbbo..',
        'ofo.oswwwwwwwwwwwwwwso..',
        'oo...oswwwwwwwwwwwwso...',
        '.....oosswwwwwwwwssoo...',
        '.......ooofsssfooo......',
        '.........offoffo........',
        '.........oo..oo.........'
    ],
    Long: [
        '..............oo..................',
        'oo..........ooffo.................',
        'ofo........offfffooooooooooo......',
        'offo....oohhhhhhhhhhhhhhhhhhhooo..',
        'offfoooobbbbbbbbbbbbbbbbbbsbbephoo',
        'offffbbbbbbbbbbbbbbbbbbbbsbbppbbbo',
        'offfosswwwwwwwwwwwwwwwwwwwwwwwwwoo',
        'offo..oosswwwwwwwwwwwwwwwwwssooo..',
        'ofo......ooooffoooooooooooooo.....',
        'oo..........offo..................',
        '.............oo...................'
    ],
    Eel: [
        '...................ooooooo........',
        '.oo..............oohhhhhhhoo......',
        'offo...........oohhbbbbbbbbhoo....',
        'offho.........ohbbbbbbbbbbsbbepo..',
        'obbbho.......ohbbbbbbbbbbbsbbppboo',
        'owwbbbo.....obbbbwwwwwwwwwwwwwwwwo',
        '.owwbbbooooobbbbwwsoooooooooooooo.',
        '..owwwbbbbbbbbbwwso...............',
        '...oowwwwwwwwwwsoo................',
        '.....ooooooooooo..................'
    ],
    Flat: [
        '.................ooo........',
        '...............oohhho.......',
        '.............oohhhhhho......',
        '...........oohhhhhhhhho.....',
        '.........oohhbbbbbbbbhho....',
        '.......oohbbbbbbbbbbbbbho...',
        '.....oohbbbbbbbbbbbbbepbho..',
        '...oobbbbbbbbbbbbbbbbbbbbbo.',
        'oooffbbbbbbbbbbbbbbbbbbbbbbo',
        '...oobbbbbbbbbbbbbbbbbbbbso.',
        '.....oosbbbbbbbbbbbbbepbso..',
        '.......oosbbbbbbbbbbbbbso...',
        '.........oossbbbbbbbbsso....',
        '...........oossbbbbbsoo.....',
        '.............oosssssoo......',
        '...............oosso........',
        '.................oo.........'
    ]
};

export interface Rgb {
    r: number;
    g: number;
    b: number;
}

const HEX = /^#[0-9a-f]{6}$/i;

const rgb = (hex: string, fallback: string): Rgb => {
    const value = HEX.test(hex) ? hex : fallback;

    return { r: parseInt(value.slice(1, 3), 16), g: parseInt(value.slice(3, 5), 16), b: parseInt(value.slice(5, 7), 16) };
};

const mix = (a: Rgb, b: Rgb, amount: number): Rgb => ({
    r: Math.round(a.r + (b.r - a.r) * amount),
    g: Math.round(a.g + (b.g - a.g) * amount),
    b: Math.round(a.b + (b.b - a.b) * amount)
});

const WHITE: Rgb = { r: 255, g: 255, b: 255 };
const BLACK: Rgb = { r: 0, g: 0, b: 0 };

/** The palette of one fish, from its three colours: body, fins, belly. */
export const paletteOf = (colors: string, pattern: FishView['pattern']) => {
    const [body, fin, belly] = colors.split(',').map((color) => color.trim());
    const base = rgb(body ?? '', '#8a96a3');
    const fins = rgb(fin ?? '', '#5d6874');
    const under = rgb(belly ?? '', '#dfe5ea');

    return {
        o: mix(fins, BLACK, 0.62),
        h: mix(base, WHITE, pattern === 'Glow' ? 0.55 : 0.32),
        b: base,
        s: mix(base, BLACK, 0.24),
        w: under,
        f: fins,
        e: WHITE,
        p: { r: 20, g: 20, b: 24 },
        // The marks of a pattern: stripes and spots in the fin colour, scales a step darker than the base.
        mark: fins,
        markLight: mix(fins, WHITE, 0.25),
        scale: mix(base, BLACK, 0.14),
        scaleLight: mix(base, WHITE, 0.12)
    };
};

/** The letter of each pixel after the pattern: stripes, spots and scales go on the body only, never on the eye or outline. */
const patterned = (mask: readonly string[], pattern: FishView['pattern']) => {
    const width = mask[0].length;
    const from = Math.round(width * 0.24);
    const to = Math.round(width * 0.74);

    return mask.map((row, y) =>
        [...row]
            .map((cell, x) => {
                const body = cell === 'h' || cell === 'b' || cell === 's';

                if (!body || x < from || x > to) return cell;

                if (pattern === 'Stripes' && Math.floor((x - from) / 3) % 2 === 1) return cell === 'h' ? 'M' : 'm';
                if (pattern === 'Spots' && (x * 5 + y * 3) % 9 === 0 && cell !== 'h') return 'm';
                if (pattern === 'Spots' && (x * 5 + y * 3) % 9 === 0) return 'M';
                if (pattern === 'Scales' && cell !== 'h' && (x + (y % 2) * 2) % 4 === 0) return 'c';
                if (pattern === 'Scales' && cell === 'h' && (x + (y % 2) * 2) % 4 === 0) return 'C';

                return cell;
            })
            .join('')
    );
};

export const SHAPES = Object.keys(MASKS) as FishView['shape'][];

export const sizeOf = (shape: FishView['shape']) => {
    const mask = MASKS[shape] ?? MASKS.Round;

    return { width: mask[0].length, height: mask.length };
};

/** The pixels of a fish as rows of colours, or null where the pixel is empty. A shadow fills every pixel with one colour. */
export const pixelsOf = (fish: Pick<FishView, 'shape' | 'pattern' | 'colors'>, shadow: Rgb | null = null): (Rgb | null)[][] => {
    const mask = patterned(MASKS[fish.shape] ?? MASKS.Round, fish.pattern);
    const palette = paletteOf(fish.colors, fish.pattern);
    const colors: Record<string, Rgb> = { ...palette, m: palette.mark, M: palette.markLight, c: palette.scale, C: palette.scaleLight };

    return mask.map((row) => [...row].map((cell) => (cell === '.' ? null : (shadow ?? colors[cell] ?? palette.b))));
};

const cache = new Map<string, string>();

/** A picture of the fish as a data address, one pixel per mask cell. The page scales it up without smoothing. */
export const spriteOf = (fish: Pick<FishView, 'shape' | 'pattern' | 'colors'>, shadow: string | null = null) => {
    const key = `${fish.shape}|${fish.pattern}|${fish.colors}|${shadow ?? ''}`;
    const known = cache.get(key);

    if (known) return known;

    const pixels = pixelsOf(fish, shadow ? rgb(shadow, '#000000') : null);
    const canvas = document.createElement('canvas');

    canvas.width = pixels[0].length;
    canvas.height = pixels.length;

    const context = canvas.getContext('2d');

    if (!context) return '';

    const image = context.createImageData(canvas.width, canvas.height);

    pixels.forEach((row, y) =>
        row.forEach((pixel, x) => {
            if (!pixel) return;

            const at = (y * canvas.width + x) * 4;
            image.data[at] = pixel.r;
            image.data[at + 1] = pixel.g;
            image.data[at + 2] = pixel.b;
            image.data[at + 3] = 255;
        })
    );
    context.putImageData(image, 0, 0);

    const url = canvas.toDataURL('image/png');
    cache.set(key, url);

    return url;
};

const FLOAT = ['...o...', '..oro..', '.orhro.', 'orrrrro', 'owwwwwo', '.owwwo.', '..ooo..', '...o...'];
const FLOAT_COLORS: Record<string, string> = { o: '#2b1a14', r: '#e8382f', h: '#ff9a8c', w: '#f4f4f4' };

let floatUrl = '';

/** The red and white float, in the same pixel style as the fish. */
export const floatSprite = () => {
    if (floatUrl) return floatUrl;

    const canvas = document.createElement('canvas');
    canvas.width = FLOAT[0].length;
    canvas.height = FLOAT.length;
    const context = canvas.getContext('2d');

    if (!context) return '';

    FLOAT.forEach((row, y) =>
        [...row].forEach((cell, x) => {
            if (cell === '.') return;

            context.fillStyle = FLOAT_COLORS[cell];
            context.fillRect(x, y, 1, 1);
        })
    );

    floatUrl = canvas.toDataURL('image/png');

    return floatUrl;
};

export const FLOAT_SIZE = { width: FLOAT[0].length, height: FLOAT.length };
