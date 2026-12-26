import { GetRenderer } from 'volt-plugin-sdk/renderer';
import { Buffer, BufferImageSource, BufferUsage, Container, Geometry, GlProgram, Mesh, RenderTexture, Shader, State, Texture, type TextureSource, UniformGroup } from 'pixi.js';
import type { Projection, RoomPlane, Shape } from './shapes';
import { HEIGHT_UNIT } from './shapes';
import { FRAGMENT, MAX_BLOCKERS, MAX_LIGHTS, TEXTURE_SLOTS, VERTEX } from './shaders';

const FLOATS_PER_CORNER = 16;
const FLOATS_PER_SPRITE = FLOATS_PER_CORNER * 4;
const BYTES = 4;

const SLOTS = Array.from({ length: TEXTURE_SLOTS }, (_, slot) => `uTexture${slot}`);
const CORNERS = [
    [0, 0],
    [1, 0],
    [1, 1],
    [0, 1]
] as const;

/** Sprites that follow each other in the draw order and share at most `TEXTURE_SLOTS` textures. The card draws them in one go. */
class Batch extends Mesh<Geometry, Shader> {
    readonly sources: TextureSource[] = [];
    first = 0;
    count = 0;
    private drawnSources: readonly TextureSource[] = [];
    private drawnFirst = 0;
    private drawnCount = 0;

    constructor(corners: Buffer, program: GlProgram, uniforms: UniformGroup, blockers: TextureSource) {
        const attribute = (format: 'float32x2' | 'float32x3' | 'float32x4', offset: number) => ({ buffer: corners, format, stride: FLOATS_PER_CORNER * BYTES, offset: offset * BYTES });
        const geometry = new Geometry({
            attributes: {
                aPosition: attribute('float32x2', 0),
                aUV: attribute('float32x2', 2),
                aSurface: attribute('float32x4', 4),
                aShape: attribute('float32x3', 8),
                aSprite: attribute('float32x3', 11),
                aLocal: attribute('float32x2', 14)
            },
            indexBuffer: new Uint32Array(0)
        });
        const state = State.for2d();

        state.blend = false;
        super({ geometry, state, shader: new Shader({ glProgram: program, resources: { uniforms, uBlockers: blockers, ...Object.fromEntries(SLOTS.map((slot) => [slot, Texture.EMPTY.source])) } }) });
    }

    start(sprite: number) {
        this.first = sprite;
        this.count = 0;
        this.sources.length = 0;
    }

    slotOf(source: TextureSource) {
        const slot = this.sources.indexOf(source);

        if (slot >= 0 || this.sources.length === TEXTURE_SLOTS) return slot;

        return this.sources.push(source) - 1;
    }

    get changed() {
        return this.first !== this.drawnFirst || this.count !== this.drawnCount || this.sources.length !== this.drawnSources.length || this.sources.some((source, index) => source !== this.drawnSources[index]);
    }

    finish() {
        this.sources.forEach((source, slot) => {
            this.shader!.resources[SLOTS[slot]] = source;
        });

        if (this.first === this.drawnFirst && this.count === this.drawnCount) return;

        const indices = new Uint32Array(this.count * 6);

        for (let sprite = 0; sprite < this.count; sprite++) {
            const corner = (this.first + sprite) * 4;

            indices.set([corner, corner + 1, corner + 2, corner, corner + 2, corner + 3], sprite * 6);
        }

        this.geometry.indexBuffer.data = indices;
        this.drawnFirst = this.first;
        this.drawnCount = this.count;
    }

    /** Lets go of the pictures after the draw, because Volt may destroy them at any time. */
    release() {
        this.drawnSources = [...this.sources];
        this.sources.forEach((_, slot) => {
            this.shader!.resources[SLOTS[slot]] = Texture.EMPTY.source;
        });
    }

    override destroy() {
        this.geometry.destroy();
        this.shader?.destroy();
        super.destroy();
    }
}

/** The colour that each pixel of the room is multiplied with. Fill it with `begin`, the lights, the blockers and the sprites, then `draw`. */
export class LightMap {
    readonly texture = RenderTexture.create({ width: 1, height: 1, scaleMode: 'nearest', dynamic: true });
    readonly root = new Container();

    private corners = new Float32Array(FLOATS_PER_SPRITE * 512);
    private readonly cornerBuffer = new Buffer({ data: this.corners, usage: BufferUsage.VERTEX | BufferUsage.COPY_DST });
    private readonly blockers = new Float32Array(MAX_BLOCKERS * 2 * 4);
    private readonly blockerSource = new BufferImageSource({ resource: this.blockers, width: MAX_BLOCKERS, height: 2, format: 'rgba32float', scaleMode: 'nearest', alphaMode: 'no-premultiply-alpha' });
    private readonly program = GlProgram.from({ vertex: VERTEX, fragment: FRAGMENT, name: 'lampglow', preferredFragmentPrecision: 'highp' });
    private readonly lights = new Float32Array(MAX_LIGHTS * 4);
    private readonly colors = new Float32Array(MAX_LIGHTS * 4);
    private readonly roomLight = new Float32Array(3);
    private readonly dimLight = new Float32Array(3);
    private readonly uniforms = new UniformGroup({
        uLightCount: { value: 0, type: 'f32' },
        uBlockerCount: { value: 0, type: 'f32' },
        uRoomLight: { value: this.roomLight, type: 'vec3<f32>' },
        uDimLight: { value: this.dimLight, type: 'vec3<f32>' },
        uLights: { value: this.lights, type: 'vec4<f32>', size: MAX_LIGHTS },
        uColors: { value: this.colors, type: 'vec4<f32>', size: MAX_LIGHTS }
    });

    private readonly batches: Batch[] = [];
    private batchCount = 0;
    private spriteCount = 0;
    private drawnLights = 0;
    private drawnBlockers = 0;
    /** Whether a value differs from the last map. An avatar that only breathes changes none, and then the card has nothing to do. */
    private changed = true;

    /** @param sprites At least the number of sprites that will be added. */
    begin(sprites: number) {
        this.batchCount = 0;
        this.spriteCount = 0;
        this.uniforms.uniforms.uLightCount = 0;
        this.uniforms.uniforms.uBlockerCount = 0;

        if (this.corners.length >= sprites * FLOATS_PER_SPRITE) return;

        this.corners = new Float32Array(Math.ceil(sprites * 1.5) * FLOATS_PER_SPRITE);
        this.cornerBuffer.data = this.corners;
        this.changed = true;
    }

    /** The light of the room itself, and the same light while a lamp is on. */
    setRoomLight(room: readonly number[], dimmed: readonly number[]) {
        for (let part = 0; part < 3; part++) {
            this.put(this.roomLight, part, room[part]);
            this.put(this.dimLight, part, dimmed[part]);
        }
    }

    addLight(x: number, y: number, z: number, reach: number, color: readonly number[], strength: number, lampId: number) {
        const at = this.uniforms.uniforms.uLightCount++ * 4;

        this.put(this.lights, at, x);
        this.put(this.lights, at + 1, y);
        this.put(this.lights, at + 2, z * HEIGHT_UNIT);
        this.put(this.lights, at + 3, reach);
        this.put(this.colors, at, color[0] * strength);
        this.put(this.colors, at + 1, color[1] * strength);
        this.put(this.colors, at + 2, color[2] * strength);
        this.put(this.colors, at + 3, lampId);
    }

    addBlocker(shape: Shape) {
        const place = this.uniforms.uniforms.uBlockerCount++ * 4;
        const size = place + MAX_BLOCKERS * 4;

        this.put(this.blockers, place, shape.x);
        this.put(this.blockers, place + 1, shape.y);
        this.put(this.blockers, place + 2, shape.z * HEIGHT_UNIT);
        this.put(this.blockers, place + 3, shape.kind);
        this.put(this.blockers, size, shape.sizeX);
        this.put(this.blockers, size + 1, shape.sizeY);
        this.put(this.blockers, size + 2, shape.sizeZ);
        this.put(this.blockers, size + 3, shape.id);
    }

    addSprite(shape: Shape, texture: Texture, x: number, y: number, scaleX: number, scaleY: number, alpha: number, roomScale: number) {
        const { uvs, trim, orig } = texture;
        const left = x + (trim?.x ?? 0) * scaleX;
        const top = y + (trim?.y ?? 0) * scaleY;
        const right = left + (trim?.width ?? orig.width) * scaleX;
        const bottom = top + (trim?.height ?? orig.height) * scaleY;
        const slot = this.slotOf(texture.source);

        this.writeCorner(0, left, top, uvs.x0, uvs.y0, shape, slot, alpha, roomScale);
        this.writeCorner(1, right, top, uvs.x1, uvs.y1, shape, slot, alpha, roomScale);
        this.writeCorner(2, right, bottom, uvs.x2, uvs.y2, shape, slot, alpha, roomScale);
        this.writeCorner(3, left, bottom, uvs.x3, uvs.y3, shape, slot, alpha, roomScale);
        this.spriteCount++;
    }

    /** Draws the next map also when no value changed, for a new picture in an old texture. */
    invalidate() {
        this.changed = true;
    }

    /** @param cutout The openings of the plane, as a picture of the whole plane with its corner at this pixel. */
    addPlane(shape: Shape, { location, leftSide, rightSide }: RoomPlane, projection: Projection, cutout: Texture, cutoutX: number, cutoutY: number) {
        const slot = this.slotOf(cutout.source);
        const x = (left: number, right: number) => projection.x(location.x + leftSide.x * left + rightSide.x * right, location.y + leftSide.y * left + rightSide.y * right, location.z + leftSide.z * left + rightSide.z * right);
        const y = (left: number, right: number) => projection.y(location.x + leftSide.x * left + rightSide.x * right, location.y + leftSide.y * left + rightSide.y * right, location.z + leftSide.z * left + rightSide.z * right);
        const middleX = x(0.5, 0.5);
        const middleY = y(0.5, 0.5);

        CORNERS.forEach(([alongLeft, alongRight], corner) => {
            const edgeX = x(alongLeft, alongRight);
            const edgeY = y(alongLeft, alongRight);
            // The drawn plane covers whole pixels, so it is up to a pixel larger than its shape.
            const cornerX = edgeX + Math.sign(edgeX - middleX);
            const cornerY = edgeY + Math.sign(edgeY - middleY);

            this.writeCorner(corner, cornerX, cornerY, (cornerX - cutoutX) / cutout.width, (cornerY - cutoutY) / cutout.height, shape, slot, 1, projection.scale);
        });
        this.spriteCount++;
    }

    /** Draws the map for a screen of this size, with the camera of the room display. `force` draws it also when no value changed. */
    draw(display: Container, width: number, height: number, force: boolean) {
        const renderer = GetRenderer();
        const { position, scale } = this.root;
        const { uLightCount, uBlockerCount } = this.uniforms.uniforms;
        let changed = this.changed || force || uLightCount !== this.drawnLights || uBlockerCount !== this.drawnBlockers || position.x !== display.x || position.y !== display.y || scale.x !== display.scale.x || scale.y !== display.scale.y;

        for (let index = 0; index < this.batchCount; index++) changed ||= this.batches[index].changed;

        if (!changed && this.root.children.length === this.batchCount) return;

        this.changed = false;
        this.drawnLights = uLightCount;
        this.drawnBlockers = uBlockerCount;
        this.texture.resize(width, height, renderer.resolution);
        this.root.removeChildren();

        for (let index = 0; index < this.batchCount; index++) {
            this.batches[index].finish();
            this.root.addChild(this.batches[index]);
        }

        this.root.position.copyFrom(display.position);
        this.root.scale.copyFrom(display.scale);
        this.cornerBuffer.update(this.spriteCount * FLOATS_PER_SPRITE * BYTES);
        this.blockerSource.update();
        this.uniforms.update();
        renderer.render({ container: this.scene, target: this.texture, clear: true, clearColor: [this.roomLight[0], this.roomLight[1], this.roomLight[2], 1] });

        for (let index = 0; index < this.batchCount; index++) this.batches[index].release();
    }

    destroy() {
        for (const batch of this.batches) batch.destroy();

        this.scene.destroy();
        this.cornerBuffer.destroy();
        this.blockerSource.destroy();
        this.texture.destroy(true);
    }

    /** The drawing library ignores the position of the container it is told to draw, so the root sits in this one. */
    private readonly scene = new Container({ children: [this.root] });

    private put(values: Float32Array, at: number, value: number) {
        const rounded = Math.fround(value);

        if (values[at] === rounded) return;

        values[at] = rounded;
        this.changed = true;
    }

    private slotOf(source: TextureSource) {
        let batch = this.batchCount > 0 ? this.batches[this.batchCount - 1] : null;
        let slot = batch ? batch.slotOf(source) : -1;

        if (!batch || slot < 0) {
            batch = this.batches[this.batchCount] ??= new Batch(this.cornerBuffer, this.program, this.uniforms, this.blockerSource);
            batch.start(this.spriteCount);
            this.batchCount++;
            slot = batch.slotOf(source);
        }

        batch.count++;

        return slot;
    }

    private writeCorner(corner: number, x: number, y: number, u: number, v: number, shape: Shape, slot: number, alpha: number, roomScale: number) {
        const { corners } = this;
        const at = this.spriteCount * FLOATS_PER_SPRITE + corner * FLOATS_PER_CORNER;

        this.put(corners, at, x);
        this.put(corners, at + 1, y);
        this.put(corners, at + 2, u);
        this.put(corners, at + 3, v);
        this.put(corners, at + 4, shape.x);
        this.put(corners, at + 5, shape.y);
        this.put(corners, at + 6, shape.z * HEIGHT_UNIT);
        this.put(corners, at + 7, shape.kind);
        this.put(corners, at + 8, shape.sizeX);
        this.put(corners, at + 9, shape.sizeY);
        this.put(corners, at + 10, shape.sizeZ);
        this.put(corners, at + 11, slot);
        this.put(corners, at + 12, alpha);
        this.put(corners, at + 13, shape.id);
        this.put(corners, at + 14, (x - shape.anchorX) / roomScale);
        this.put(corners, at + 15, (y - shape.anchorY) / roomScale);
    }
}
