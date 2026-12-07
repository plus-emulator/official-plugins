import { useEffect, useState } from 'react';
import { GetRoomEngine, GetSessionDataManager, type IImageResult, Vector3d } from 'volt-plugin-sdk/renderer';

export interface Picture {
    src: string;
    width: number;
    height: number;
}

/** An item name of a floor furni, such as `petfood9`. An address of a picture has a slash or a colon. */
export const isFurniName = (image: string) => /^[a-z0-9_*]+$/i.test(image);

const draw = (name: string, typeId: number, size: number) =>
    new Promise<HTMLImageElement | null>((resolve) => {
        let done = false;
        const finish = async (result: IImageResult | null) => {
            if (done) return;
            done = true;
            resolve(result?.data ? await result.getImage() : null);
        };
        const engine = GetRoomEngine();
        // A furni that is not downloaded yet comes as a grey placeholder first; the listener gets the real one.
        const loaded = engine.isRoomContentTypeLoaded(name);
        const result = engine.getFurnitureFloorImage(typeId, new Vector3d(2), size, {
            imageReady: (ready) => void finish(ready),
            imageFailed: () => void finish(null)
        });

        // A furni that never comes, such as one without files on the hotel, falls back to the drawn fish.
        setTimeout(() => void finish(null), 10000);

        if (!result) void finish(null);
        else if (loaded && result.data) void finish(result);
    });

/** The furni without its see-through floor shadow, cut to its pixels, in one colour when a shadow colour is given. */
const cleaned = (image: HTMLImageElement, shadow: string | null): Picture | null => {
    const canvas = document.createElement('canvas');
    canvas.width = image.width;
    canvas.height = image.height;
    const context = canvas.getContext('2d');

    if (!context || !canvas.width || !canvas.height) return null;

    context.drawImage(image, 0, 0);

    const pixels = context.getImageData(0, 0, canvas.width, canvas.height);
    const tint = shadow ? [parseInt(shadow.slice(1, 3), 16), parseInt(shadow.slice(3, 5), 16), parseInt(shadow.slice(5, 7), 16)] : null;
    let left = canvas.width;
    let top = canvas.height;
    let right = -1;
    let bottom = -1;

    for (let y = 0; y < canvas.height; y++) {
        for (let x = 0; x < canvas.width; x++) {
            const at = (y * canvas.width + x) * 4;

            if (pixels.data[at + 3] < 128) {
                pixels.data[at + 3] = 0;
                continue;
            }

            if (tint) [pixels.data[at], pixels.data[at + 1], pixels.data[at + 2]] = tint;
            pixels.data[at + 3] = 255;
            left = Math.min(left, x);
            right = Math.max(right, x);
            top = Math.min(top, y);
            bottom = Math.max(bottom, y);
        }
    }

    if (right < 0) return null;

    const width = right - left + 1;
    const height = bottom - top + 1;
    const out = document.createElement('canvas');
    out.width = width;
    out.height = height;
    context.putImageData(pixels, 0, 0);
    out.getContext('2d')?.drawImage(canvas, left, top, width, height, 0, 0, width, height);

    return { src: out.toDataURL('image/png'), width, height };
};

const pictures = new Map<string, Promise<Picture | null>>();

/**
 * The furni as the room draws it, in the size of the room. A furni bigger than the box comes in the small room size.
 * With a shadow colour, every pixel of the furni gets that colour.
 */
export const furniPicture = (name: string, box: number, shadow: string | null) => {
    const key = `${name}|${box}|${shadow ?? ''}`;
    let picture = pictures.get(key);

    if (!picture) {
        picture = (async () => {
            const data = GetSessionDataManager().getFloorItemDataByName(name);

            if (!data) return null;

            const image = await draw(name, data.id, 64);
            const big = image && cleaned(image, shadow);

            if (!big || (big.width <= box && big.height <= box)) return big;

            const small = await draw(name, data.id, 32);

            return (small && cleaned(small, shadow)) ?? big;
        })().catch(() => null);
        pictures.set(key, picture);
        // The furni data may come later, so a miss is tried again next time.
        void picture.then((found) => found || pictures.delete(key));
    }

    return picture;
};

export const useFurniPicture = (name: string, box: number, shadow: string | null) => {
    const [picture, setPicture] = useState<Picture | null | undefined>(undefined);

    useEffect(() => {
        let alive = true;

        setPicture(undefined);
        if (!isFurniName(name)) return;

        void furniPicture(name, box, shadow).then((found) => {
            if (alive) setPicture(found);
        });

        return () => {
            alive = false;
        };
    }, [name, box, shadow]);

    return picture;
};
