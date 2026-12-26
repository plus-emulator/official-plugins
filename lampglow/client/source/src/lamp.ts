import { GetRenderer, type IRoomObject, type IRoomObjectSpriteVisualization } from 'volt-plugin-sdk/renderer';
import { Container, Sprite } from 'pixi.js';

/** The light of a lamp in one state, read from its own picture. */
export interface Light {
    /** Pixels of the furni from its place up to the middle of its bright part, at room scale 64. */
    readonly rise: number;
    readonly color: readonly [number, number, number];
}

/** The colour of a white bulb. It also warms up the colour of a lamp that has its own. */
const BULB = [1, 0.84, 0.62] as const;
const PLAIN: Light = { rise: 40, color: BULB };

interface StatefulVisualization {
    readonly data?: { hasAnimation?(scale: number, animation: number): boolean };
    readonly _animationData?: { readonly animationId: number };
}

/** The renderer gives the animations between two states an id from here up. */
const FIRST_SWITCH_ANIMATION = 1000000;

/** A reversed lamp shines in state 0. A furni with only one state has no switch, so it always shines. */
export const isOn = (lamp: IRoomObject, reversed: boolean) => lamp.getState(0) > 0 !== reversed || !(lamp.visualization as unknown as StatefulVisualization).data?.hasAnimation?.(64, 1);

/** Whether the lamp shows the picture of its state, and not the animation of the switch. */
export const hasSettled = (lamp: IRoomObject) => ((lamp.visualization as unknown as StatefulVisualization)._animationData?.animationId ?? 0) < FIRST_SWITCH_ANIMATION;

/** Finds the colour and the middle of the bright pixels, so a red lantern gives red light from the height of its shade. */
export const readLight = (lamp: IRoomObject): Light => {
    const picture = new Container();

    for (const sprite of (lamp.visualization as IRoomObjectSpriteVisualization).sprites) {
        if (!sprite.visible || !sprite.texture) continue;

        const part = new Sprite({ texture: sprite.texture, x: sprite.offsetX, y: sprite.offsetY, tint: sprite.color, alpha: sprite.alpha / 255, blendMode: sprite.blendMode });

        if (sprite.flipH) part.scale.x = -1;

        picture.addChild(part);
    }

    if (!picture.children.length) return PLAIN;

    const { top } = picture.getLocalBounds();
    const { pixels, width } = GetRenderer().extract.pixels({ target: picture, resolution: 1 });

    picture.destroy({ children: true });

    let total = 0;
    let row = 0;
    let red = 0;
    let green = 0;
    let blue = 0;

    for (let at = 0; at < pixels.length; at += 4) {
        const weight = (Math.max(pixels[at], pixels[at + 1], pixels[at + 2]) / 255) ** 6;

        total += weight;
        row += weight * Math.floor(at / 4 / width);
        red += weight * pixels[at];
        green += weight * pixels[at + 1];
        blue += weight * pixels[at + 2];
    }

    if (total === 0) return PLAIN;

    const color = [red * BULB[0], green * BULB[1], blue * BULB[2]] as const;
    const most = Math.max(...color);

    return { rise: -(top + row / total), color: [color[0] / most, color[1] / most, color[2] / most] };
};
