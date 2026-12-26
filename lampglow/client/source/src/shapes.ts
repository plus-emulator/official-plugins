import { type IRoomGeometry, type IRoomObject, type IRoomObjectSpriteVisualization, type IVector3D, RoomObjectVariable, Vector3d } from 'volt-plugin-sdk/renderer';
import { Surface, type SurfaceKind } from './shaders';

/** The length of one room height unit in tiles: a tile side is 45.25 pixels before the camera tilts it, a height unit 39.19. */
export const HEIGHT_UNIT = 0.8165;

const TILE_HEIGHT = 32;
/** Lower furni, such as rugs, take light like the floor and block none. */
const FLAT_HEIGHT = 0.2;
const BODY_RADIUS = 0.3;

/** What the light needs to know about one thing in the room. `anchor` is the canvas pixel of the place. */
export interface Shape {
    readonly id: number;
    kind: SurfaceKind;
    x: number;
    y: number;
    z: number;
    /** Half the width, half the length and the height of a box or a body, or the direction that a flat thing faces. */
    sizeX: number;
    sizeY: number;
    sizeZ: number;
    anchorX: number;
    anchorY: number;
}

export interface RoomPlane {
    readonly uniqueId: number;
    /** Changes when its windows or its door change. */
    readonly patchLayoutId: number;
    readonly type: number;
    readonly location: IVector3D;
    readonly leftSide: IVector3D;
    readonly rightSide: IVector3D;
    readonly normal: IVector3D;
}

const LANDSCAPE_PLANE = 3;

/** Where a point of the room is on the canvas. The room camera has no perspective, so one step along each axis describes it. */
export class Projection {
    readonly scale: number;
    private readonly origin: IVector3D;
    private readonly stepX: IVector3D;
    private readonly stepY: IVector3D;
    private readonly stepZ: IVector3D;

    constructor(
        geometry: IRoomGeometry,
        private readonly width: number,
        private readonly height: number
    ) {
        const at = (x: number, y: number, z: number) => geometry.getScreenPosition(new Vector3d(x, y, z)) ?? new Vector3d();

        this.scale = geometry.scale / 64;
        this.origin = at(0, 0, 0);
        this.stepX = Vector3d.dif(at(1, 0, 0), this.origin);
        this.stepY = Vector3d.dif(at(0, 1, 0), this.origin);
        this.stepZ = Vector3d.dif(at(0, 0, 1), this.origin);
    }

    x(x: number, y: number, z: number) {
        return Math.trunc(this.width / 2) + this.origin.x + this.stepX.x * x + this.stepY.x * y + this.stepZ.x * z;
    }

    y(x: number, y: number, z: number) {
        return Math.trunc(this.height / 2) + this.origin.y + this.stepX.y * x + this.stepY.y * y + this.stepZ.y * z;
    }
}

const place = (shape: Shape, projection: Projection, x: number, y: number, z: number) => {
    shape.x = x;
    shape.y = y;
    shape.z = z;
    shape.anchorX = projection.x(x, y, z);
    shape.anchorY = projection.y(x, y, z);
};

const resize = (shape: Shape, x: number, y: number, z: number) => {
    shape.sizeX = x;
    shape.sizeY = y;
    shape.sizeZ = z;
};

export const newShape = (id: number): Shape => ({ id, kind: Surface.unlit, x: 0, y: 0, z: 0, sizeX: 0, sizeY: 0, sizeZ: 0, anchorX: 0, anchorY: 0 });

/** The box of a furni: the tiles it stands on, made slimmer and as high as its picture. */
export const shapeFloorFurni = (shape: Shape, object: IRoomObject, isLamp: boolean, projection: Projection) => {
    const { x, y, z } = object.getLocation();
    const turned = object.getDirection().x % 180 === 90;
    const width = object.model.getValue<number>(RoomObjectVariable.FURNITURE_SIZE_X) || 1;
    const length = object.model.getValue<number>(RoomObjectVariable.FURNITURE_SIZE_Y) || 1;
    const sizeX = turned ? length : width;
    const sizeY = turned ? width : length;

    place(shape, projection, x + (sizeX - 1) / 2, y + (sizeY - 1) / 2, z);

    let left = 0;
    let right = 0;
    let top = 0;

    for (const sprite of (object.visualization as IRoomObjectSpriteVisualization).sprites) {
        if (!sprite.visible || !sprite.texture || sprite.alpha < 128 || sprite.blendMode === 'add') continue;

        const start = sprite.flipH ? -sprite.offsetX - sprite.width : sprite.offsetX;

        left = Math.min(left, start);
        right = Math.max(right, start + sprite.width);
        top = Math.min(top, sprite.offsetY);
    }

    const depth = projection.scale * 16 * (sizeX + sizeY);
    const height = (shape.anchorY - projection.y(x, y, z) - top - depth / 2) / (projection.scale * TILE_HEIGHT);
    const filled = Math.min(Math.max((right - left) / (depth * 2), 0.25), 0.94) / 2;

    shape.kind = isLamp ? Surface.lamp : height < FLAT_HEIGHT ? Surface.flat : Surface.box;

    if (shape.kind === Surface.box) resize(shape, sizeX * filled, sizeY * filled, height * HEIGHT_UNIT);
    else resize(shape, 0, 0, 1);
};

export const shapeWallFurni = (shape: Shape, object: IRoomObject, projection: Projection) => {
    const { x, y, z } = object.getLocation();
    const facesX = object.getDirection().x % 360 === 90;

    place(shape, projection, x, y, z);
    resize(shape, facesX ? 1 : 0, facesX ? 0 : 1, 0);
    shape.kind = Surface.flat;
};

export const shapeBody = (shape: Shape, object: IRoomObject, projection: Projection) => {
    const { x, y, z } = object.getLocation();
    let top = 0;

    for (const sprite of (object.visualization as IRoomObjectSpriteVisualization).sprites) if (sprite.visible && sprite.alpha === 255) top = Math.min(top, sprite.offsetY);

    place(shape, projection, x, y, z);
    resize(shape, BODY_RADIUS, BODY_RADIUS, Math.min(Math.max(-top / (projection.scale * TILE_HEIGHT), 0.5), 3) * HEIGHT_UNIT);
    shape.kind = Surface.body;
};

export const shapePlane = (shape: Shape, plane: RoomPlane, projection: Projection) => {
    const { location, normal } = plane;
    const length = Math.hypot(normal.x, normal.y, normal.z) * (normal.x + normal.y + normal.z < 0 ? -1 : 1) || 1;

    place(shape, projection, location.x, location.y, location.z);
    resize(shape, normal.x / length, normal.y / length, normal.z / length);
    shape.kind = plane.type === LANDSCAPE_PLANE ? Surface.unlit : Surface.flat;
};
