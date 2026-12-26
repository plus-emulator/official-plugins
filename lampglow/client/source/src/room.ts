import { GetRenderer, GetRoomEngine, type IRoomObject, type IRoomObjectSprite, type IRoomPlaneDrawData, type IRoomRenderingCanvas, RoomObjectCategory } from 'volt-plugin-sdk/renderer';
import { Container, RenderTexture, Sprite, Texture } from 'pixi.js';
import type { LightMap } from './lightMap';
import { newShape, Projection, type RoomPlane, type Shape, shapeBody, shapeFloorFurni, shapePlane, shapeWallFurni } from './shapes';
import { MAX_BLOCKERS, Surface } from './shaders';

/** One drawn sprite. Entry `n` belongs to child `n` of the canvas display. */
interface DrawnSprite {
    readonly name: string;
    readonly x: number;
    readonly y: number;
    /** Null from the moment the thing leaves the room until the next picture of the room. */
    readonly sprite: IRoomObjectSprite | null;
}

/** Private fields of Volt that the plugin reads. Check them after a Volt update: open access has no promise between versions. */
interface CanvasInside {
    readonly _sortableSprites: readonly DrawnSprite[];
    readonly _container: { readonly objects: ReadonlyMap<unknown, IRoomObject> };
}

interface Known {
    readonly shape: Shape;
    readonly category: number;
    picture: number;
    objectVersion: number;
    spriteVersion: number;
    isLamp: boolean;
    seen: number;
}

interface KnownPlane {
    readonly plane: RoomPlane;
    readonly shape: Shape;
    /** Null until it is drawn, and in a plane without openings. */
    cutout: RenderTexture | null;
    /** Whether the plane changed after its cutout was drawn. */
    stale: boolean;
}

const CATEGORIES = [RoomObjectCategory.FLOOR, RoomObjectCategory.WALL, RoomObjectCategory.UNIT];

/**
 * One picture of where a plane is and where its openings are. The renderer draws the parts of a wall around its windows and its door from
 * separate pictures, and a landscape only from those.
 */
const drawCutout = ({ width, height, direct, patches }: IRoomPlaneDrawData, old: RenderTexture | null) => {
    const rest = direct ? 1 : 0;
    const cutout = old ?? RenderTexture.create({ width, height, resolution: 1, scaleMode: 'nearest' });
    const parts = new Container();

    cutout.resize(width, height);

    for (const patch of patches) {
        const { x, y } = patch;

        parts.addChild(new Sprite({ texture: Texture.WHITE, x, y, width: patch.width, height: patch.height, blendMode: 'erase' }), new Sprite({ texture: patch.texture, x, y }));
    }

    GetRenderer().render({ container: parts, target: cutout, clear: true, clearColor: [rest, rest, rest, rest] });
    parts.destroy({ children: true });

    return cutout;
};

/** The shapes of everything in one room. It measures a thing again only after that thing changed. */
export class RoomShapes {
    projection!: Projection;
    width = 0;
    height = 0;

    private readonly inside: CanvasInside;
    private readonly known = new Map<number, Known>();
    private readonly planes = new Map<number, KnownPlane>();
    private readonly near: { shape: Shape; distance: number }[] = [];
    /** The object that draws the floor, the walls and the landscape. */
    private planeOwner = -1;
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
            this.forgetPlanes();
        }

        this.round++;

        for (const object of this.inside._container.objects.values()) {
            const { visualization } = object;

            if (!visualization) continue;

            const known = this.known.get(object.instanceId) ?? this.meet(object);
            const lamp = known.category === RoomObjectCategory.FLOOR && isLamp(object.id);

            known.seen = this.round;

            if (!moved && known.picture === visualization.instanceId && known.objectVersion === object.updateCounter && known.spriteVersion === visualization.updateSpriteCounter && known.isLamp === lamp) continue;

            known.picture = visualization.instanceId;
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

    destroy() {
        this.forgetPlanes();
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

            if (!sprite || !child?.visible || sprite.blendMode === 'add') continue;

            const known = this.known.get(Number(name));
            // A sprite with a Wired highlight draws another texture than its own.
            const texture = child.sourceTexture ?? child.texture;

            if (!known) continue;

            const plane = known.shape.id === this.planeOwner ? this.planes.get(sprite.id) : null;

            if (plane && sprite.planeDrawData) {
                this.addPlane(map, plane, sprite.planeDrawData, x, y);

                continue;
            }

            if ((!plane && !known.category) || texture.destroyed || !texture.source) continue;

            map.addSprite(plane?.shape ?? known.shape, texture, x, y, child.scale.x, child.scale.y, child.alpha, this.projection.scale);
        }
    }

    private addPlane(map: LightMap, known: KnownPlane, drawData: IRoomPlaneDrawData, x: number, y: number) {
        const { plane, shape } = known;

        const hasOpenings = !drawData.direct || drawData.patches.length > 0;

        if (hasOpenings && known.stale) {
            known.cutout = drawCutout(drawData, known.cutout);
            known.stale = false;
            map.invalidate();
        }

        map.addPlane(shape, plane, this.projection, (hasOpenings && known.cutout) || Texture.WHITE, x, y);
    }

    private meet(object: IRoomObject): Known {
        const engine = GetRoomEngine();
        const category = CATEGORIES.find((entry) => engine.getRoomObject(this.roomId, object.id, entry)?.instanceId === object.instanceId) ?? 0;
        const known = { shape: newShape(object.instanceId), category, picture: -1, objectVersion: -1, spriteVersion: -1, isLamp: false, seen: 0 };

        this.known.set(object.instanceId, known);

        return known;
    }

    private readPlanes(object: IRoomObject) {
        const planes = (object.visualization as unknown as { readonly _planes?: readonly RoomPlane[] })._planes;

        if (!planes) return;

        const before = new Map(this.planes);

        this.planes.clear();
        this.planeOwner = object.instanceId;

        for (const plane of planes) {
            const shape = newShape(-1);
            const cutout = before.get(plane.uniqueId)?.cutout ?? null;

            shapePlane(shape, plane, this.projection);
            this.planes.set(plane.uniqueId, { plane, shape, cutout, stale: true });
            before.delete(plane.uniqueId);
        }

        for (const { cutout } of before.values()) cutout?.destroy(true);
    }

    private forgetPlanes() {
        for (const { cutout } of this.planes.values()) cutout?.destroy(true);

        this.planes.clear();
    }
}
