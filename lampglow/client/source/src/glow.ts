import { GetAvatarRenderManager, GetRenderer, GetRoomEngine, GetStage, type IRoomObject, type IRoomRenderingCanvas, RoomObjectCategory } from 'volt-plugin-sdk/renderer';
import { Container, type Filter, Sprite, Texture } from 'pixi.js';
import { isOn, type Light, readLight } from './lamp';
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
    state: number;
    light: Light | null;
}

const FADE_MS = 350;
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
    private readonly halos: Sprite[] = [];
    private readonly lamps = new Map<number, Lamp>();
    private readonly lit: Shape[] = [];
    private overlay: Container | null = null;
    private room: RoomShapes | null = null;
    private mood: MoodLight | null = null;
    private settings: GlowSettings = { brightness: 1, reach: 6, roomDim: 0 };
    private enabled = true;
    private stale = true;
    private drawing = false;
    private lastDraw = 0;

    constructor() {
        GetRenderer().runners.prerender.add(this);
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

        this.lamps.set(furniId, { reversed, level: 0, state: -1, light: null });
        this.refresh();
    }

    removeLamp(furniId: number) {
        if (this.lamps.delete(furniId)) this.refresh();
    }

    clear() {
        this.lamps.clear();
        this.hide();
    }

    destroy() {
        GetRenderer().runners.prerender.remove(this);
        this.clear();
        this.haloTexture.destroy(true);
        this.map.destroy();
    }

    /** The drawing library calls this before each picture. Volt draws none while the room stands still, so a still room costs nothing. */
    prerender({ container }: { container: Container }) {
        if (container === GetStage()) this.draw();
    }

    /** Volt may not draw by itself after a change that only the plugin knows. */
    private refresh() {
        this.stale = true;
        this.draw();
    }

    private draw() {
        if (this.drawing) return;

        this.drawing = true;

        try {
            this.drawRoom();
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

        if (![...this.lamps.values()].some((lamp) => lamp.level > 0)) return this.hide();

        this.show(canvas);

        // New avatar pictures can take the place of the old ones in the same texture.
        const repaint = this.stale || GetAvatarRenderManager().lastCompositionFlushJobs > 0;

        if (!faded && !repaint && !canvas.canvasUpdated) return;

        this.stale = false;
        this.room ??= new RoomShapes(canvas, roomId);
        this.drawLight(this.room, canvas, roomId, repaint);
    }

    /** Moves every lamp towards on or off, and tells whether one moved. */
    private fade(roomId: number) {
        const now = performance.now();
        const step = Math.min((now - this.lastDraw) / FADE_MS, 0.2);
        let moved = false;

        this.lastDraw = now;

        for (const [id, lamp] of this.lamps) {
            const object = this.find(roomId, id);
            const on = object?.isReady ? isOn(object, lamp.reversed) : false;
            const level = on ? Math.min(lamp.level + step, 1) : Math.max(lamp.level - step, 0);

            if (level !== lamp.level) moved = true;

            lamp.level = level;

            // The picture of a new state is complete once the switch animation is over.
            if (on && object && level === 1 && lamp.state !== object.getState(0)) {
                lamp.light = readLight(object);
                lamp.state = object.getState(0);
                moved = true;
            }
        }

        return moved;
    }

    private drawLight(room: RoomShapes, canvas: IRoomRenderingCanvas, roomId: number, repaint: boolean) {
        const { map, lit } = this;
        const { brightness, reach, roomDim } = this.settings;

        room.update((furniId) => (this.lamps.get(furniId)?.level ?? 0) > 0.5);
        map.begin(room.spriteCount);
        lit.length = 0;

        let brightest = 0;

        for (const [id, lamp] of this.lamps) {
            const object = lamp.level > 0 ? this.find(roomId, id) : null;
            const shape = object && room.shapeOf(object);

            if (!shape || lit.length === MAX_LIGHTS) continue;

            const halo = this.halos[lit.length];
            const rise = lamp.light?.rise ?? 40;
            const color = lamp.light?.color ?? WHITE;
            const { display } = canvas;
            const { scale } = room.projection;

            lit.push(shape);
            brightest = Math.max(brightest, lamp.level);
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
            mood.map((part) => Math.min(part, 1 - roomDim * brightest))
        );
        room.addBlockers(map, lit, reach);
        room.addSprites(map);
        map.draw(canvas.display, room.width, room.height, repaint);
    }

    private find(roomId: number, furniId: number): IRoomObject | null {
        return GetRoomEngine().getRoomObject(roomId, furniId, RoomObjectCategory.FLOOR);
    }

    /** Volt destroys the picture of a room with everything in it when the player leaves, so each room gets its own overlay. */
    private show({ master, display }: IRoomRenderingCanvas) {
        if (this.overlay?.parent !== master) {
            this.hide();
            this.halos.length = 0;

            for (let index = 0; index < MAX_LIGHTS; index++) this.halos.push(new Sprite({ texture: this.haloTexture, anchor: 0.5, blendMode: 'add' }));

            this.overlay = new Container({ eventMode: 'none', label: 'lampglow', children: [new Sprite({ texture: this.map.texture, blendMode: 'multiply' }), ...this.halos] });
            master.addChildAt(this.overlay, master.getChildIndex(display) + 1);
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

    private hide() {
        const master = this.overlay?.parent;

        if (master && this.mood && Math.min(this.mood.red, this.mood.green, this.mood.blue) < 1) master.filters = [...((master.filters ?? []) as readonly Filter[]), this.mood];

        if (!this.overlay?.destroyed) this.overlay?.destroy({ children: true });

        this.overlay = null;
        this.room = null;
        this.mood = null;
    }
}
