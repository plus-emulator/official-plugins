import { GetRoomEngine, type IRoomObject, type IRoomObjectSprite, type IRoomRenderingCanvas, RoomObjectCategory } from 'volt-plugin-sdk/renderer';
import type { Sprite } from 'pixi.js';
import type { LightMap } from './lightMap';
import { newShape, Projection, type RoomPlane, type Shape, shapeBody, shapeFloorFurni, shapePlane, shapeWallFurni } from './shapes';
import { MAX_BLOCKERS, Surface } from './shaders';

/** One drawn sprite. Entry `n` belongs to child `n` of the canvas display. */
interface DrawnSprite {
    readonly name: string;
    readonly x: number;
    readonly y: number;
    readonly sprite: IRoomObjectSprite;
}

/** Private fields of Volt that the plugin reads. Check them after a Volt update: open access has no promise between versions. */
interface CanvasInside {
    readonly _sortableSprites: readonly DrawnSprite[];
    readonly _container: { readonly objects: ReadonlyMap<unknown, IRoomObject> };
}

interface Known {
    readonly shape: Shape;
    readonly category: number;
    objectVersion: number;
    spriteVersion: number;
    isLamp: boolean;
    seen: number;
}

const CATEGORIES = [RoomObjectCategory.FLOOR, RoomObjectCategory.WALL, RoomObjectCategory.UNIT];

/** The shapes of everything in one room. It measures a thing again only after that thing changed. */
export class RoomShapes {
    projection!: Projection;
    width = 0;
    height = 0;

    private readonly inside: CanvasInside;
    private readonly known = new Map<number, Known>();
    private readonly planes = new Map<object, { readonly plane: RoomPlane; readonly shape: Shape }>();
    private readonly near: { shape: Shape; distance: number }[] = [];
    private geometryVersion = -1;
    private round = 0;

    constructor(
        readonly canvas: IRoomRenderingCanvas,
        private readonly roomId: number
    ) {
        this.inside = canvas as unknown as CanvasInside;
    }

    get spriteCount() {
        return this.inside._sortableSprites.length;
    }

    update(isLamp: (furniId: number) => boolean) {
        const { canvas } = this;
        // The canvas counts its zoom in its size, but the screen and the place of the sprites do not change with it.
        const width = Math.round(canvas.width / canvas.scale);
        const height = Math.round(canvas.height / canvas.scale);
        const moved = canvas.geometry.updateId !== this.geometryVersion || width !== this.width || height !== this.height;

        if (moved) {
            this.geometryVersion = canvas.geometry.updateId;
            this.width = width;
            this.height = height;
            this.projection = new Projection(canvas.geometry, width, height);
            this.planes.clear();
        }

        this.round++;

        for (const object of this.inside._container.objects.values()) {
            const { visualization } = object;

            if (!visualization) continue;

            const known = this.known.get(object.instanceId) ?? this.meet(object);
            const lamp = known.category === RoomObjectCategory.FLOOR && isLamp(object.id);

            known.seen = this.round;

            if (!moved && known.objectVersion === object.updateCounter && known.spriteVersion === visualization.updateSpriteCounter && known.isLamp === lamp) continue;

            known.objectVersion = object.updateCounter;
            known.spriteVersion = visualization.updateSpriteCounter;
            known.isLamp = lamp;

            if (known.category === RoomObjectCategory.FLOOR) shapeFloorFurni(known.shape, object, lamp, this.projection);
            else if (known.category === RoomObjectCategory.WALL) shapeWallFurni(known.shape, object, this.projection);
            else if (known.category === RoomObjectCategory.UNIT) shapeBody(known.shape, object, this.projection);
            else this.readPlanes(object);
        }

        for (const [id, known] of this.known) if (known.seen !== this.round) this.known.delete(id);
    }

    shapeOf(object: IRoomObject) {
        return this.known.get(object.instanceId)?.shape;
    }

    /** Adds the things that can stand between the lamps and the room, the closest ones when there are too many. */
    addBlockers(map: LightMap, lamps: readonly Shape[], reach: number) {
        const { near } = this;

        near.length = 0;

        for (const { shape } of this.known.values()) {
            if (shape.kind !== Surface.box && shape.kind !== Surface.body) continue;

            let distance = Infinity;

            for (const lamp of lamps) distance = Math.min(distance, Math.hypot(lamp.x - shape.x, lamp.y - shape.y));

            if (distance < reach) near.push({ shape, distance });
        }

        if (near.length > MAX_BLOCKERS) near.sort((first, second) => first.distance - second.distance);

        for (let index = 0; index < Math.min(near.length, MAX_BLOCKERS); index++) map.addBlocker(near[index].shape);
    }

    addSprites(map: LightMap) {
        const children = this.canvas.display.children as readonly (Sprite & { sourceTexture?: Sprite['texture'] })[];
        const sprites = this.inside._sortableSprites;

        for (let index = 0; index < sprites.length; index++) {
            const { sprite, name, x, y } = sprites[index];
            const child = children[index];

            if (!child?.visible || sprite.blendMode === 'add') continue;

            if (sprite.planeDrawData) {
                const known = this.planes.get(sprite.planeDrawData);

                if (known) map.addPlane(known.shape, known.plane, this.projection);

                continue;
            }

            const known = this.known.get(Number(name));
            // A sprite with a Wired highlight draws another texture than its own.
            const texture = child.sourceTexture ?? child.texture;

            if (!known?.category || texture.destroyed || !texture.source) continue;

            map.addSprite(known.shape, texture, x, y, child.scale.x, child.scale.y, child.alpha, this.projection.scale);
        }
    }

    private meet(object: IRoomObject): Known {
        const engine = GetRoomEngine();
        const category = CATEGORIES.find((entry) => engine.getRoomObject(this.roomId, object.id, entry)?.instanceId === object.instanceId) ?? 0;
        const known = { shape: newShape(object.instanceId), category, objectVersion: -1, spriteVersion: -1, isLamp: false, seen: 0 };

        this.known.set(object.instanceId, known);

        return known;
    }

    private readPlanes(object: IRoomObject) {
        const planes = (object.visualization as unknown as { readonly _planes?: readonly RoomPlane[] })._planes;

        if (!planes) return;

        this.planes.clear();

        for (const plane of planes) {
            if (!plane.drawData) continue;

            const shape = newShape(-1);

            shapePlane(shape, plane, this.projection);
            this.planes.set(plane.drawData, { plane, shape });
        }
    }
}
