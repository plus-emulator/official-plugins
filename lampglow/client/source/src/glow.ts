import { GetAvatarRenderManager, GetRenderer, GetRoomEngine, GetStage, type IRoomObject, type IRoomRenderingCanvas, RoomObjectCategory } from 'volt-plugin-sdk/renderer';
import { Container, type Filter, Matrix, type RenderOptions, Sprite, Texture } from 'pixi.js';
import { hasSettled, isOn, type Light, readLight } from './lamp';
import { LightMap } from './lightMap';
import { RoomShapes } from './room';
import type { Shape } from './shapes';
import { MAX_LIGHTS } from './shaders';

export interface GlowSettings {
    /** 1 is the normal brightness. */
    readonly brightness: number;
    /** In tiles. */
    readonly reach: number;
    /** 0 leaves the room as it is, 1 makes it black. */
    readonly roomDim: number;
}

/** The filter of Volt for the mood light of a room. */
interface MoodLight extends Filter {
    red: number;
    green: number;
    blue: number;
}

interface Lamp {
    readonly reversed: boolean;
    level: number;
    /** When the switch animation was last seen. */
    switched: number;
    /** The state that `light` was read from. */
    state: number;
    light: Light | null;
}

const FADE_MS = 350;
/** The picture of a state follows this long after its switch animation, also on a slow computer. */
const SETTLE_MS = 250;
const LIGHT_STRENGTH = 3;
const HALO_PIXELS = 72;
const HALO_STRENGTH = 0.34;
const WHITE = [1, 1, 1];

const haloTexture = () => {
    const canvas = document.createElement('canvas');
    const size = HALO_PIXELS * 2;

    canvas.width = canvas.height = size;

    const context = canvas.getContext('2d')!;
    const gradient = context.createRadialGradient(size / 2, size / 2, 0, size / 2, size / 2, size / 2);

    for (let step = 0; step <= 8; step++) gradient.addColorStop(step / 8, `rgba(255, 255, 255, ${(1 - step / 8) ** 3})`);

    context.fillStyle = gradient;
    context.fillRect(0, 0, size, size);

    return Texture.from(canvas);
};

const isMoodLight = (filter: Filter): filter is MoodLight => 'red' in filter && 'green' in filter && 'blue' in filter;

/** Lights the room on screen with its lamps: a light map over the room, and a halo around each lamp. */
export class Glow {
    private readonly map = new LightMap();
    private readonly haloTexture = haloTexture();
    private readonly mapSprite = new Sprite({ texture: this.map.texture, blendMode: 'multiply' });
    private readonly halos = Array.from({ length: MAX_LIGHTS }, () => new Sprite({ texture: this.haloTexture, anchor: 0.5, blendMode: 'add' }));
    private readonly lamps = new Map<number, Lamp>();
    private readonly lit: Shape[] = [];
    private overlay: Container | null = null;
    /** Everything that Volt draws of the room. The overlay is in it. */
    private master: Container | null = null;
    private room: RoomShapes | null = null;
    private mood: MoodLight | null = null;
    private settings: GlowSettings = { brightness: 1, reach: 6, roomDim: 0 };
    private enabled = true;
    private stopped = false;
    private stale = true;
    private refreshing = false;
    private drawing = false;
    /** Whether a lamp is on whose colour is not known yet, because its switch animation still runs. */
    private waiting = false;
    /** The level of the brightest lamp. */
    private brightest = 0;
    private lastDraw = 0;

    /** @param fades False for a photo: a lamp that is on shines at once. */
    constructor(private readonly fades = true) {
        GetRenderer().runners.prerender.add(this);
        GetRenderer().runners.postrender.add(this);
    }

    configure(settings: GlowSettings) {
        this.settings = settings;
        this.refresh();
    }

    setEnabled(enabled: boolean) {
        this.enabled = enabled;
        this.refresh();
    }

    addLamp(furniId: number, reversed: boolean) {
        if (this.lamps.has(furniId)) return;

        this.lamps.set(furniId, { reversed, level: 0, switched: 0, state: -1, light: null });
        this.refresh();
    }

    removeLamp(furniId: number) {
        if (this.lamps.delete(furniId)) this.refresh();
    }

    /** Forgets the room and its lamps. */
    clear() {
        this.lamps.clear();
        this.hide();
        this.room?.destroy();
        this.room = null;
    }

    /** Draws the light of now, for a picture that the drawing library does not announce. */
    draw() {
        this.stale = true;
        this.guard(() => this.drawRoom());
    }

    destroy() {
        this.stopped = true;
        GetRenderer().runners.prerender.remove(this);
        GetRenderer().runners.postrender.remove(this);
        this.clear();

        if (!this.overlay?.destroyed) this.overlay?.destroy();

        for (const sprite of [this.mapSprite, ...this.halos]) sprite.destroy();

        this.haloTexture.destroy(true);
        this.map.destroy();
    }

    /** The drawing library calls this before each picture. Volt draws none while the room stands still, so a still room costs nothing. */
    prerender({ container }: RenderOptions) {
        if (container === GetStage()) this.guard(() => this.drawRoom());
    }

    /** The camera blur of Volt draws the room a second time, moved and without what lies over it, so that picture gets the light here. */
    postrender({ container, target, transform }: RenderOptions) {
        if (container !== this.room?.canvas.display || !transform || transform === container.localTransform) return;

        this.guard(() => {
            // The camera can have moved the room after the last light map.
            this.drawRoom();

            if (!this.overlay?.visible) return;

            const { position, scale } = container;
            const camera = new Matrix(scale.x, 0, 0, scale.y, position.x, position.y);

            GetRenderer().render({ container: this.overlay, target, clear: false, transform: transform.clone().append(camera.invert()) });
        });
    }

    /** Volt may not draw by itself after a change that only the plugin knows. Many changes in a row give one picture. */
    private refresh() {
        this.stale = true;

        if (this.refreshing) return;

        this.refreshing = true;
        queueMicrotask(() => {
            this.refreshing = false;
            this.guard(() => this.drawRoom());
        });
    }

    /** An error that reaches the drawing library stops the whole client, so an error here only ends the light. */
    private guard(step: () => void) {
        if (this.drawing || this.stopped) return;

        this.drawing = true;

        try {
            step();
        } catch (error) {
            this.stopped = true;
            queueMicrotask(() => {
                throw error;
            });
            this.hide();
        } finally {
            this.drawing = false;
        }
    }

    private drawRoom() {
        const engine = GetRoomEngine();
        const roomId = engine.activeRoomId;
        const canvas = this.enabled && this.lamps.size > 0 ? engine.getRoomInstanceRenderingCanvas(roomId, 1) : null;

        if (!canvas?.display) return this.hide();

        const faded = this.fade(roomId);

        if (this.brightest === 0) return this.hide();

        this.show(canvas);

        // New avatar pictures can take the place of the old ones in the same texture.
        const repaint = this.stale || GetAvatarRenderManager().lastCompositionFlushJobs > 0;

        if (!faded && !repaint && !this.waiting && !canvas.canvasUpdated) return;

        if (this.room?.canvas !== canvas) {
            this.room?.destroy();
            this.room = new RoomShapes(canvas, roomId);
        }

        this.stale = false;
        this.drawLight(this.room, canvas, roomId, repaint);
    }

    /** Moves every lamp towards on or off, and tells whether one moved. */
    private fade(roomId: number) {
        const now = performance.now();
        const step = this.fades ? Math.min((now - this.lastDraw) / FADE_MS, 0.2) : 1;
        let moved = false;

        this.lastDraw = now;
        this.brightest = 0;

        for (const [id, lamp] of this.lamps) {
            const object = this.find(roomId, id);
            const on = object?.isReady ? isOn(object, lamp.reversed) : false;
            const level = on ? Math.min(lamp.level + step, 1) : Math.max(lamp.level - step, 0);

            if (level !== lamp.level) moved = true;
            if (object && !hasSettled(object)) lamp.switched = now;

            lamp.level = level;
            this.brightest = Math.max(this.brightest, level);
        }

        return moved;
    }

    private drawLight(room: RoomShapes, canvas: IRoomRenderingCanvas, roomId: number, repaint: boolean) {
        const { map, lit } = this;
        const { brightness, reach, roomDim } = this.settings;

        room.update((furniId) => (this.lamps.get(furniId)?.level ?? 0) > 0.5);
        map.begin(room.spriteCount);
        lit.length = 0;
        this.waiting = false;

        for (const [id, lamp] of this.lamps) {
            if (lit.length === MAX_LIGHTS) break;

            const object = lamp.level > 0 ? this.find(roomId, id) : null;
            const shape = object && room.shapeOf(object);

            if (!shape) continue;

            const state = object.getState(0);

            if (lamp.level === 1 && lamp.state !== state) {
                if (this.lastDraw - lamp.switched > SETTLE_MS) {
                    lamp.light = readLight(object);
                    lamp.state = state;
                } else this.waiting = true;
            }

            const halo = this.halos[lit.length];
            const rise = lamp.light?.rise ?? 40;
            const color = lamp.light?.color ?? WHITE;
            const { display } = canvas;
            const { scale } = room.projection;

            lit.push(shape);
            map.addLight(shape.x, shape.y, shape.z + Math.max(rise / 32, 0.3), reach, color, brightness * LIGHT_STRENGTH * lamp.level, shape.id);
            halo.position.set(display.x + shape.anchorX * display.scale.x, display.y + (shape.anchorY - rise * scale) * display.scale.y);
            halo.scale.set(Math.abs(display.scale.x) * scale);
            halo.tint = color as [number, number, number];
            halo.alpha = Math.min(HALO_STRENGTH * brightness, 1) * lamp.level;
        }

        this.halos.forEach((halo, index) => {
            halo.visible = index < lit.length;
        });

        const mood = this.mood ? [this.mood.red, this.mood.green, this.mood.blue] : WHITE;

        map.setRoomLight(
            mood,
            mood.map((part) => Math.min(part, 1 - roomDim * this.brightest))
        );
        room.addBlockers(map, lit, reach);
        room.addSprites(map);
        // Volt stops drawing a still room, but not while the light map changes.
        map.draw(canvas.display, room.width, room.height, repaint || this.waiting);
    }

    private find(roomId: number, furniId: number): IRoomObject | null {
        return GetRoomEngine().getRoomObject(roomId, furniId, RoomObjectCategory.FLOOR);
    }

    private show({ master, display }: IRoomRenderingCanvas) {
        // Volt destroys everything over a room when the player leaves it. The sprites are not destroyed with the overlay.
        if (!this.overlay || this.overlay.destroyed) this.overlay = new Container({ eventMode: 'none', label: 'lampglow', visible: false, children: [this.mapSprite, ...this.halos] });
        this.master = master;

        if (this.overlay.parent !== master) master.addChildAt(this.overlay, master.getChildIndex(display) + 1);

        if (!this.overlay.visible) {
            this.overlay.visible = true;
            this.stale = true;
        }

        // The mood light would darken the lamps too, so the light map takes over its colour.
        const filters = (master.filters ?? []) as readonly Filter[];
        const mood = filters.find(isMoodLight);

        if (!mood) return;

        this.mood = mood;
        this.stale = true;
        master.filters = filters.filter((filter) => filter !== mood);
    }

    /** Takes the light off the room and gives the mood light back to Volt. */
    private hide() {
        const { overlay, master, mood } = this;

        this.mood = null;
        this.master = null;

        if (!overlay || overlay.destroyed || !master) return;

        overlay.visible = false;

        if (mood && Math.min(mood.red, mood.green, mood.blue) < 1) master.filters = [...((master.filters ?? []) as readonly Filter[]), mood];
    }
}
