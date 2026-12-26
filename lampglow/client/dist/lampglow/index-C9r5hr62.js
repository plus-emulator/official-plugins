var f = globalThis.__voltSharedModules["volt-plugin-sdk"].Checkbox, 
// ../../../../../final-wireds/Volt/packages/plugin-sdk/standins/renderer.js
e = globalThis.__voltSharedModules["@volt/renderer"], t = (e, t) => e[t], p = /* @__PURE__ */ t(e, "GetAvatarRenderManager"), i = /* @__PURE__ */ t(e, "GetRenderer"), a = /* @__PURE__ */ t(e, "GetRoomEngine"), o = /* @__PURE__ */ t(e, "GetRoomSessionManager"), s = /* @__PURE__ */ t(e, "GetStage"), c = /* @__PURE__ */ t(e, "RoomObjectCategory"), l = /* @__PURE__ */ t(e, "RoomObjectOperationType"), u = /* @__PURE__ */ t(e, "RoomObjectVariable"), d = /* @__PURE__ */ t(e, "Vector3d"), 
// ../../../../../final-wireds/Volt/packages/plugin-sdk/standins/pixi.js
n = globalThis.__voltSharedModules["pixi.js"], r = (e, t) => e[t], m = /* @__PURE__ */ r(n, "Buffer"), h = /* @__PURE__ */ r(n, "BufferImageSource"), g = /* @__PURE__ */ r(n, "BufferUsage"), _ = /* @__PURE__ */ r(n, "Container"), v = /* @__PURE__ */ r(n, "Geometry"), y = /* @__PURE__ */ r(n, "GlProgram"), b = /* @__PURE__ */ r(n, "Matrix"), x = /* @__PURE__ */ r(n, "Mesh"), S = /* @__PURE__ */ r(n, "RenderTexture"), C = /* @__PURE__ */ r(n, "Shader"), w = /* @__PURE__ */ r(n, "Sprite"), T = /* @__PURE__ */ r(n, "State"), E = /* @__PURE__ */ r(n, "Texture"), D = /* @__PURE__ */ r(n, "UniformGroup"), 
// src/lamp.ts
O = [
	1,
	.84,
	.62
], k = {
	rise: 40,
	color: O
}, ee = 1e6, te = (e, t) => e.getState(0) > 0 !== t || !e.visualization.data?.hasAnimation?.(64, 1), ne = (e) => (e.visualization._animationData?.animationId ?? 0) < ee, A = (e) => {
	let t = new _();
	for (let n of e.visualization.sprites) {
		if (!n.visible || !n.texture) continue;
		let e = new w({
			texture: n.texture,
			x: n.offsetX,
			y: n.offsetY,
			tint: n.color,
			alpha: n.alpha / 255,
			blendMode: n.blendMode
		});
		n.flipH && (e.scale.x = -1), t.addChild(e);
	}
	if (!t.children.length) return k;
	let { top: n } = t.getLocalBounds(), { pixels: r, width: a } = i().extract.pixels({
		target: t,
		resolution: 1
	});
	t.destroy({ children: !0 });
	let o = 0, s = 0, c = 0, l = 0, u = 0;
	for (let e = 0; e < r.length; e += 4) {
		let t = (Math.max(r[e], r[e + 1], r[e + 2]) / 255) ** 6;
		o += t, s += t * Math.floor(e / 4 / a), c += t * r[e], l += t * r[e + 1], u += t * r[e + 2];
	}
	if (o === 0) return k;
	let d = [
		c * O[0],
		l * O[1],
		u * O[2]
	], f = Math.max(...d);
	return {
		rise: -(n + s / o),
		color: [
			d[0] / f,
			d[1] / f,
			d[2] / f
		]
	};
}, j = {
	flat: 0,
	box: 1,
	body: 2,
	unlit: 3,
	lamp: 4
}, M = Array.from({ length: 8 }, (e, t) => t), N = `#version 300 es
precision highp float;

in vec2 vUV;
in vec2 vLocal;
flat in vec4 vSurface;
flat in vec3 vShape;
flat in vec3 vSprite;

out vec4 finalColor;

${M.map((e) => `uniform sampler2D uTexture${e};`).join("\n")}
uniform highp sampler2D uBlockers;
uniform float uLightCount;
uniform float uBlockerCount;
uniform vec3 uRoomLight;
uniform vec3 uDimLight;
uniform vec4 uLights[8];
uniform vec4 uColors[8];

const vec3 VIEW = vec3(1.0, 1.0, 0.8165);
const vec3 RIGHT = vec3(0.7071, -0.7071, 0.0);
const vec3 FRONT = vec3(0.7071, 0.7071, 0.0);
const float TILE = 45.255;
const float HEIGHT = 39.19;

float spriteAlpha()
{
    int slot = int(vSprite.x + 0.5);
${M.map((e) => `    if(slot == ${e}) return textureLod(uTexture${e}, vUV, 0.0).a;`).join("\n")}

    return 1.0;
}

/** How much of the light one blocker takes away, with an edge that gets softer further behind the blocker. */
float blocked(vec3 point, vec3 toLight, float distanceToLight, vec4 place, vec4 shape)
{
    if(place.w > 1.5)
    {
        vec2 flatWay = toLight.xy;
        float along = clamp(dot(place.xy - point.xy, flatWay) / max(dot(flatWay, flatWay), 0.0001), 0.0, 1.0);
        vec3 nearest = point + (toLight * along);
        float edge = 0.05 + (0.3 * along);
        float side = 1.0 - smoothstep(max(shape.x - edge, 0.0), shape.x + edge, length(nearest.xy - place.xy));
        float height = nearest.z - place.z;

        return side * smoothstep(-0.05, 0.05, height) * (1.0 - smoothstep(shape.z - 0.2, shape.z + 0.1, height));
    }

    vec3 low = vec3(place.xy - shape.xy, place.z);
    vec3 high = vec3(place.xy + shape.xy, place.z + shape.z);

    if(all(greaterThan(point, low + 0.02)) && all(lessThan(point, high - 0.02))) return 0.0;

    vec3 way = toLight + (vec3(equal(toLight, vec3(0.0))) * 0.0001);
    vec3 first = (low - point) / way;
    vec3 second = (high - point) / way;
    vec3 near = min(first, second);
    vec3 far = max(first, second);
    float enter = max(max(near.x, near.y), max(near.z, 0.0));
    float leave = min(min(far.x, far.y), min(far.z, 0.98));

    return smoothstep(0.0, 0.08 + (0.7 * enter), (leave - enter) * distanceToLight);
}

float shadow(vec3 point, vec3 toLight, float distanceToLight, float lampId)
{
    float open = 1.0;

    for(int index = 0; index < 32; index++)
    {
        if(float(index) >= uBlockerCount) break;

        vec4 shape = texelFetch(uBlockers, ivec2(index, 1), 0);

        if((shape.w == vSprite.z) || (shape.w == lampId)) continue;

        open *= 1.0 - blocked(point, toLight, distanceToLight, texelFetch(uBlockers, ivec2(index, 0), 0), shape);

        if(open < 0.01) return 0.0;
    }

    return open;
}

void main(void)
{
    if((spriteAlpha() * vSprite.y) < 0.35) discard;

    int kind = int(vSurface.w + 0.5);

    if(kind >= ${j.unlit})
    {
        finalColor = vec4((kind == ${j.lamp}) ? vec3(1.0) : uRoomLight, 1.0);

        return;
    }

    vec3 base = vec3((vLocal.x / 64.0) + (vLocal.y / 32.0), (vLocal.y / 32.0) - (vLocal.x / 64.0), 0.0);
    vec3 point;
    vec3 normal;

    if(kind == ${j.box})
    {
        vec3 low = vec3(-vShape.xy, 0.0);
        vec3 high = vShape;
        vec3 enter = (low - base) / VIEW;
        vec3 leave = (high - base) / VIEW;
        float back = max(enter.x, max(enter.y, enter.z));
        float front = min(leave.x, min(leave.y, leave.z));

        point = clamp(base + (VIEW * ((front > back) ? front : ((front + back) * 0.5))), low, high);

        vec3 rounded = (point - ((low + high) * 0.5)) / max((high - low) * 0.5, 0.01);

        normal = normalize((rounded * rounded * rounded * rounded * rounded) + (VIEW * 0.12));
    }
    else if(kind == ${j.body})
    {
        float across = clamp(vLocal.x / (TILE * vShape.x), -1.0, 1.0);
        float forward = sqrt(1.0 - (across * across));
        float height = ((forward * vShape.x * TILE * 0.5) - vLocal.y) / HEIGHT;

        point = (((RIGHT * across) + (FRONT * forward)) * vShape.x) + vec3(0.0, 0.0, max(height, 0.0));
        normal = normalize((RIGHT * across) + (FRONT * forward) + vec3(0.0, 0.0, 0.1 + (0.8 * smoothstep(vShape.z * 0.7, vShape.z, height))));
    }
    else
    {
        point = base - (VIEW * (dot(vShape, base) / dot(vShape, VIEW)));
        normal = vShape;
    }

    point += vSurface.xyz;

    vec3 light = vec3(0.0);

    for(int index = 0; index < 8; index++)
    {
        if(float(index) >= uLightCount) break;

        vec4 lamp = uLights[index];
        vec4 color = uColors[index];
        vec3 toLight = lamp.xyz - point;
        float far = length(toLight);

        if(far >= lamp.w) continue;

        float end = far / lamp.w;
        float fade = 1.0 - (end * end * end * end);
        float strength = (fade * fade) / (1.0 + (far * far * 0.3));
        float facing = clamp((dot(normal, toLight / max(far, 0.001)) + 0.12) / 1.12, 0.0, 1.0);
        float direct = (facing > 0.0) ? (facing * shadow(point + (normal * 0.03), toLight, far, color.w)) : 0.0;

        light += color.rgb * strength * (direct + 0.1);
    }

    float grain = fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) - 0.5;

    float most = max(light.r, max(light.g, light.b));
    vec3 lit = (light / max(most, 0.001)) * (1.0 - exp(-most));

    finalColor = vec4(uDimLight + (max(lit - (uDimLight * lit), 0.0)) + (grain / 255.0), 1.0);
}`, 
// src/shapes.ts
P = .8165, F = 32, re = .2, I = .3, L = 3, R = class {
	width;
	height;
	scale;
	origin;
	stepX;
	stepY;
	stepZ;
	constructor(e, t, n) {
		this.width = t, this.height = n;
		let r = (t, n, r) => e.getScreenPosition(new d(t, n, r)) ?? new d();
		this.scale = e.scale / 64, this.origin = r(0, 0, 0), this.stepX = d.dif(r(1, 0, 0), this.origin), this.stepY = d.dif(r(0, 1, 0), this.origin), this.stepZ = d.dif(r(0, 0, 1), this.origin);
	}
	x(e, t, n) {
		return Math.trunc(this.width / 2) + this.origin.x + this.stepX.x * e + this.stepY.x * t + this.stepZ.x * n;
	}
	y(e, t, n) {
		return Math.trunc(this.height / 2) + this.origin.y + this.stepX.y * e + this.stepY.y * t + this.stepZ.y * n;
	}
}, z = (e, t, n, r, i) => {
	e.x = n, e.y = r, e.z = i, e.anchorX = t.x(n, r, i), e.anchorY = t.y(n, r, i);
}, B = (e, t, n, r) => {
	e.sizeX = t, e.sizeY = n, e.sizeZ = r;
}, V = (e) => ({
	id: e,
	kind: j.unlit,
	x: 0,
	y: 0,
	z: 0,
	sizeX: 0,
	sizeY: 0,
	sizeZ: 0,
	anchorX: 0,
	anchorY: 0
}), H = (e, t, n, r) => {
	let { x: i, y: a, z: o } = t.getLocation(), s = t.getDirection().x % 180 == 90, c = t.model.getValue(u.FURNITURE_SIZE_X) || 1, l = t.model.getValue(u.FURNITURE_SIZE_Y) || 1, d = s ? l : c, f = s ? c : l;
	z(e, r, i + (d - 1) / 2, a + (f - 1) / 2, o);
	let p = 0, m = 0, h = 0;
	for (let e of t.visualization.sprites) {
		if (!e.visible || !e.texture || e.alpha < 128 || e.blendMode === "add") continue;
		let t = e.flipH ? -e.offsetX - e.width : e.offsetX;
		p = Math.min(p, t), m = Math.max(m, t + e.width), h = Math.min(h, e.offsetY);
	}
	let g = r.scale * 16 * (d + f), _ = (e.anchorY - r.y(i, a, o) - h - g / 2) / (r.scale * F), v = Math.min(Math.max((m - p) / (g * 2), .25), .94) / 2;
	e.kind = n ? j.lamp : _ < re ? j.flat : j.box, e.kind === j.box ? B(e, d * v, f * v, _ * P) : B(e, 0, 0, 1);
}, U = (e, t, n) => {
	let { x: r, y: i, z: a } = t.getLocation(), o = t.getDirection().x % 360 == 90;
	z(e, n, r, i, a), B(e, +!!o, +!o, 0), e.kind = j.flat;
}, W = (e, t, n) => {
	let { x: r, y: i, z: a } = t.getLocation(), o = 0;
	for (let e of t.visualization.sprites) e.visible && e.alpha === 255 && (o = Math.min(o, e.offsetY));
	z(e, n, r, i, a), B(e, I, I, Math.min(Math.max(-o / (n.scale * F), .5), 3) * P), e.kind = j.body;
}, G = (e, t, n) => {
	let { location: r, normal: i } = t, a = Math.hypot(i.x, i.y, i.z) * (i.x + i.y + i.z < 0 ? -1 : 1) || 1;
	z(e, n, r.x, r.y, r.z), B(e, i.x / a, i.y / a, i.z / a), e.kind = t.type === L ? j.unlit : j.flat;
}, 
// src/lightMap.ts
K = 16, q = 64, J = 4, Y = Array.from({ length: 8 }, (e, t) => `uTexture${t}`), X = [
	[0, 0],
	[1, 0],
	[1, 1],
	[0, 1]
], ie = class extends x {
	sources = [];
	first = 0;
	count = 0;
	drawnSources = [];
	drawnFirst = 0;
	drawnCount = 0;
	constructor(e, t, n, r) {
		let i = (t, n) => ({
			buffer: e,
			format: t,
			stride: 64,
			offset: n * J
		}), a = new v({
			attributes: {
				aPosition: i("float32x2", 0),
				aUV: i("float32x2", 2),
				aSurface: i("float32x4", 4),
				aShape: i("float32x3", 8),
				aSprite: i("float32x3", 11),
				aLocal: i("float32x2", 14)
			},
			indexBuffer: /* @__PURE__ */ new Uint32Array()
		}), o = T.for2d();
		o.blend = !1, super({
			geometry: a,
			state: o,
			shader: new C({
				glProgram: t,
				resources: {
					uniforms: n,
					uBlockers: r,
					...Object.fromEntries(Y.map((e) => [e, E.EMPTY.source]))
				}
			})
		});
	}
	start(e) {
		this.first = e, this.count = 0, this.sources.length = 0;
	}
	slotOf(e) {
		let t = this.sources.indexOf(e);
		return t >= 0 || this.sources.length === 8 ? t : this.sources.push(e) - 1;
	}
	get changed() {
		return this.first !== this.drawnFirst || this.count !== this.drawnCount || this.sources.length !== this.drawnSources.length || this.sources.some((e, t) => e !== this.drawnSources[t]);
	}
	finish() {
		if (this.sources.forEach((e, t) => {
			this.shader.resources[Y[t]] = e;
		}), this.first === this.drawnFirst && this.count === this.drawnCount) return;
		let e = new Uint32Array(this.count * 6);
		for (let t = 0; t < this.count; t++) {
			let n = (this.first + t) * 4;
			e.set([
				n,
				n + 1,
				n + 2,
				n,
				n + 2,
				n + 3
			], t * 6);
		}
		this.geometry.indexBuffer.data = e, this.drawnFirst = this.first, this.drawnCount = this.count;
	}
	release() {
		this.drawnSources = [...this.sources], this.sources.forEach((e, t) => {
			this.shader.resources[Y[t]] = E.EMPTY.source;
		});
	}
	destroy() {
		this.geometry.destroy(), this.shader?.destroy(), super.destroy();
	}
}, ae = class {
	texture = S.create({
		width: 1,
		height: 1,
		scaleMode: "nearest",
		dynamic: !0
	});
	root = new _();
	corners = new Float32Array(q * 512);
	cornerBuffer = new m({
		data: this.corners,
		usage: g.VERTEX | g.COPY_DST
	});
	blockers = /* @__PURE__ */ new Float32Array(256);
	blockerSource = new h({
		resource: this.blockers,
		width: 32,
		height: 2,
		format: "rgba32float",
		scaleMode: "nearest",
		alphaMode: "no-premultiply-alpha"
	});
	program = y.from({
		vertex: "#version 300 es\nin vec2 aPosition;\nin vec2 aUV;\nin vec4 aSurface;\nin vec3 aShape;\nin vec3 aSprite;\nin vec2 aLocal;\n\nout vec2 vUV;\nout vec2 vLocal;\nflat out vec4 vSurface;\nflat out vec3 vShape;\nflat out vec3 vSprite;\n\nuniform mat3 uProjectionMatrix;\nuniform mat3 uWorldTransformMatrix;\nuniform mat3 uTransformMatrix;\n\nvoid main(void)\n{\n    gl_Position = vec4((uProjectionMatrix * uWorldTransformMatrix * uTransformMatrix * vec3(aPosition, 1.0)).xy, 0.0, 1.0);\n\n    vUV = aUV;\n    vLocal = aLocal;\n    vSurface = aSurface;\n    vShape = aShape;\n    vSprite = aSprite;\n}",
		fragment: N,
		name: "lampglow",
		preferredFragmentPrecision: "highp"
	});
	lights = /* @__PURE__ */ new Float32Array(32);
	colors = /* @__PURE__ */ new Float32Array(32);
	roomLight = /* @__PURE__ */ new Float32Array(3);
	dimLight = /* @__PURE__ */ new Float32Array(3);
	uniforms = new D({
		uLightCount: {
			value: 0,
			type: "f32"
		},
		uBlockerCount: {
			value: 0,
			type: "f32"
		},
		uRoomLight: {
			value: this.roomLight,
			type: "vec3<f32>"
		},
		uDimLight: {
			value: this.dimLight,
			type: "vec3<f32>"
		},
		uLights: {
			value: this.lights,
			type: "vec4<f32>",
			size: 8
		},
		uColors: {
			value: this.colors,
			type: "vec4<f32>",
			size: 8
		}
	});
	batches = [];
	batchCount = 0;
	spriteCount = 0;
	drawnLights = 0;
	drawnBlockers = 0;
	changed = !0;
	begin(e) {
		this.batchCount = 0, this.spriteCount = 0, this.uniforms.uniforms.uLightCount = 0, this.uniforms.uniforms.uBlockerCount = 0, this.corners.length >= e * q || (this.corners = new Float32Array(Math.ceil(e * 1.5) * q), this.cornerBuffer.data = this.corners, this.changed = !0);
	}
	setRoomLight(e, t) {
		for (let n = 0; n < 3; n++) this.put(this.roomLight, n, e[n]), this.put(this.dimLight, n, t[n]);
	}
	addLight(e, t, n, r, i, a, o) {
		let s = this.uniforms.uniforms.uLightCount++ * 4;
		this.put(this.lights, s, e), this.put(this.lights, s + 1, t), this.put(this.lights, s + 2, n * P), this.put(this.lights, s + 3, r), this.put(this.colors, s, i[0] * a), this.put(this.colors, s + 1, i[1] * a), this.put(this.colors, s + 2, i[2] * a), this.put(this.colors, s + 3, o);
	}
	addBlocker(e) {
		let t = this.uniforms.uniforms.uBlockerCount++ * 4, n = t + 128;
		this.put(this.blockers, t, e.x), this.put(this.blockers, t + 1, e.y), this.put(this.blockers, t + 2, e.z * P), this.put(this.blockers, t + 3, e.kind), this.put(this.blockers, n, e.sizeX), this.put(this.blockers, n + 1, e.sizeY), this.put(this.blockers, n + 2, e.sizeZ), this.put(this.blockers, n + 3, e.id);
	}
	addSprite(e, t, n, r, i, a, o, s) {
		let { uvs: c, trim: l, orig: u } = t, d = n + (l?.x ?? 0) * i, f = r + (l?.y ?? 0) * a, p = d + (l?.width ?? u.width) * i, m = f + (l?.height ?? u.height) * a, h = this.slotOf(t.source);
		this.writeCorner(0, d, f, c.x0, c.y0, e, h, o, s), this.writeCorner(1, p, f, c.x1, c.y1, e, h, o, s), this.writeCorner(2, p, m, c.x2, c.y2, e, h, o, s), this.writeCorner(3, d, m, c.x3, c.y3, e, h, o, s), this.spriteCount++;
	}
	addPlane(e, { location: t, leftSide: n, rightSide: r }, i, a, o, s) {
		let c = this.slotOf(a.source), l = (e, a) => i.x(t.x + n.x * e + r.x * a, t.y + n.y * e + r.y * a, t.z + n.z * e + r.z * a), u = (e, a) => i.y(t.x + n.x * e + r.x * a, t.y + n.y * e + r.y * a, t.z + n.z * e + r.z * a), d = l(.5, .5), f = u(.5, .5);
		X.forEach(([t, n], r) => {
			let p = l(t, n), m = u(t, n), h = p + Math.sign(p - d), g = m + Math.sign(m - f);
			this.writeCorner(r, h, g, (h - o) / a.width, (g - s) / a.height, e, c, 1, i.scale);
		}), this.spriteCount++;
	}
	draw(e, t, n, r) {
		let a = i(), { position: o, scale: s } = this.root, { uLightCount: c, uBlockerCount: l } = this.uniforms.uniforms, u = this.changed || r || c !== this.drawnLights || l !== this.drawnBlockers || o.x !== e.x || o.y !== e.y || s.x !== e.scale.x || s.y !== e.scale.y;
		for (let e = 0; e < this.batchCount; e++) u ||= this.batches[e].changed;
		if (u || this.root.children.length !== this.batchCount) {
			this.changed = !1, this.drawnLights = c, this.drawnBlockers = l, this.texture.resize(t, n, a.resolution), this.root.removeChildren();
			for (let e = 0; e < this.batchCount; e++) this.batches[e].finish(), this.root.addChild(this.batches[e]);
			this.root.position.copyFrom(e.position), this.root.scale.copyFrom(e.scale), this.cornerBuffer.update(this.spriteCount * q * J), this.blockerSource.update(), this.uniforms.update(), a.render({
				container: this.scene,
				target: this.texture,
				clear: !0,
				clearColor: [
					this.roomLight[0],
					this.roomLight[1],
					this.roomLight[2],
					1
				]
			});
			for (let e = 0; e < this.batchCount; e++) this.batches[e].release();
		}
	}
	destroy() {
		for (let e of this.batches) e.destroy();
		this.scene.destroy(), this.cornerBuffer.destroy(), this.blockerSource.destroy(), this.texture.destroy(!0);
	}
	scene = new _({ children: [this.root] });
	put(e, t, n) {
		let r = Math.fround(n);
		e[t] !== r && (e[t] = r, this.changed = !0);
	}
	slotOf(e) {
		let t = this.batchCount > 0 ? this.batches[this.batchCount - 1] : null, n = t ? t.slotOf(e) : -1;
		return (!t || n < 0) && ((t = this.batches[this.batchCount] ??= new ie(this.cornerBuffer, this.program, this.uniforms, this.blockerSource)).start(this.spriteCount), this.batchCount++, n = t.slotOf(e)), t.count++, n;
	}
	writeCorner(e, t, n, r, i, a, o, s, c) {
		let { corners: l } = this, u = this.spriteCount * q + e * K;
		this.put(l, u, t), this.put(l, u + 1, n), this.put(l, u + 2, r), this.put(l, u + 3, i), this.put(l, u + 4, a.x), this.put(l, u + 5, a.y), this.put(l, u + 6, a.z * P), this.put(l, u + 7, a.kind), this.put(l, u + 8, a.sizeX), this.put(l, u + 9, a.sizeY), this.put(l, u + 10, a.sizeZ), this.put(l, u + 11, o), this.put(l, u + 12, s), this.put(l, u + 13, a.id), this.put(l, u + 14, (t - a.anchorX) / c), this.put(l, u + 15, (n - a.anchorY) / c);
	}
}, 
// src/room.ts
oe = [
	c.FLOOR,
	c.WALL,
	c.UNIT
], se = ({ width: e, height: t, direct: n, patches: r }) => {
	let a = +!!n, o = S.create({
		width: e,
		height: t,
		resolution: 1,
		scaleMode: "nearest"
	}), s = new _();
	for (let e of r) {
		let { x: t, y: n } = e;
		s.addChild(new w({
			texture: E.WHITE,
			x: t,
			y: n,
			width: e.width,
			height: e.height,
			blendMode: "erase"
		}), new w({
			texture: e.texture,
			x: t,
			y: n
		}));
	}
	return i().render({
		container: s,
		target: o,
		clear: !0,
		clearColor: [
			a,
			a,
			a,
			a
		]
	}), s.destroy({ children: !0 }), o;
}, ce = class {
	canvas;
	roomId;
	projection;
	width = 0;
	height = 0;
	inside;
	known = /* @__PURE__ */ new Map();
	planes = /* @__PURE__ */ new Map();
	near = [];
	planeOwner = -1;
	geometryVersion = -1;
	round = 0;
	constructor(e, t) {
		this.canvas = e, this.roomId = t, this.inside = e;
	}
	get spriteCount() {
		return this.inside._sortableSprites.length;
	}
	update(e) {
		let { canvas: t } = this, n = Math.round(t.width / t.scale), r = Math.round(t.height / t.scale), i = t.geometry.updateId !== this.geometryVersion || n !== this.width || r !== this.height;
		i && (this.geometryVersion = t.geometry.updateId, this.width = n, this.height = r, this.projection = new R(t.geometry, n, r), this.forgetPlanes()), this.round++;
		for (let t of this.inside._container.objects.values()) {
			let { visualization: n } = t;
			if (!n) continue;
			let r = this.known.get(t.instanceId) ?? this.meet(t), a = r.category === c.FLOOR && e(t.id);
			r.seen = this.round, (i || r.picture !== n.instanceId || r.objectVersion !== t.updateCounter || r.spriteVersion !== n.updateSpriteCounter || r.isLamp !== a) && (r.picture = n.instanceId, r.objectVersion = t.updateCounter, r.spriteVersion = n.updateSpriteCounter, r.isLamp = a, r.category === c.FLOOR ? H(r.shape, t, a, this.projection) : r.category === c.WALL ? U(r.shape, t, this.projection) : r.category === c.UNIT ? W(r.shape, t, this.projection) : this.readPlanes(t));
		}
		for (let [e, t] of this.known) t.seen !== this.round && this.known.delete(e);
	}
	destroy() {
		this.forgetPlanes();
	}
	shapeOf(e) {
		return this.known.get(e.instanceId)?.shape;
	}
	addBlockers(e, t, n) {
		let { near: r } = this;
		r.length = 0;
		for (let { shape: e } of this.known.values()) {
			if (e.kind !== j.box && e.kind !== j.body) continue;
			let i = 1e400;
			for (let n of t) i = Math.min(i, Math.hypot(n.x - e.x, n.y - e.y));
			i < n && r.push({
				shape: e,
				distance: i
			});
		}
		r.length > 32 && r.sort((e, t) => e.distance - t.distance);
		for (let t = 0; t < Math.min(r.length, 32); t++) e.addBlocker(r[t].shape);
	}
	addSprites(e) {
		let t = this.canvas.display.children, n = this.inside._sortableSprites;
		for (let r = 0; r < n.length; r++) {
			let { sprite: i, name: a, x: o, y: s } = n[r], c = t[r];
			if (!i || !c?.visible || i.blendMode === "add") continue;
			let l = this.known.get(Number(a)), u = c.sourceTexture ?? c.texture;
			if (!l) continue;
			let d = l.shape.id === this.planeOwner ? this.planes.get(i.id) : null;
			d && i.planeDrawData ? this.addPlane(e, d, i.planeDrawData, o, s) : (d || l.category) && !u.destroyed && u.source && e.addSprite(d?.shape ?? l.shape, u, o, s, c.scale.x, c.scale.y, c.alpha, this.projection.scale);
		}
	}
	addPlane(e, t, n, r, i) {
		let { plane: a, shape: o } = t;
		(!n.direct || n.patches.length > 0) && (t.cutout ??= se(n)), e.addPlane(o, a, this.projection, t.cutout ?? E.WHITE, r, i);
	}
	meet(e) {
		let t = a(), n = oe.find((n) => t.getRoomObject(this.roomId, e.id, n)?.instanceId === e.instanceId) ?? 0, r = {
			shape: V(e.instanceId),
			category: n,
			picture: -1,
			objectVersion: -1,
			spriteVersion: -1,
			isLamp: !1,
			seen: 0
		};
		return this.known.set(e.instanceId, r), r;
	}
	readPlanes(e) {
		let t = e.visualization._planes;
		if (t) {
			this.forgetPlanes(), this.planeOwner = e.instanceId;
			for (let e of t) {
				let t = V(-1);
				G(t, e, this.projection), this.planes.set(e.uniqueId, {
					plane: e,
					shape: t,
					cutout: null
				});
			}
		}
	}
	forgetPlanes() {
		for (let { cutout: e } of this.planes.values()) e?.destroy(!0);
		this.planes.clear();
	}
}, 
// src/glow.ts
le = 350, ue = 3, de = .34, Z = [
	1,
	1,
	1
], et = () => {
	let e = document.createElement("canvas");
	e.width = e.height = 144;
	let t = e.getContext("2d"), n = t.createRadialGradient(72, 72, 0, 72, 72, 72);
	for (let e = 0; e <= 8; e++) n.addColorStop(e / 8, `rgba(255, 255, 255, ${(1 - e / 8) ** 3})`);
	return t.fillStyle = n, t.fillRect(0, 0, 144, 144), E.from(e);
}, tt = (e) => "red" in e && "green" in e && "blue" in e, Q = class {
	map = new ae();
	haloTexture = et();
	mapSprite = new w({
		texture: this.map.texture,
		blendMode: "multiply"
	});
	halos = Array.from({ length: 8 }, () => new w({
		texture: this.haloTexture,
		anchor: .5,
		blendMode: "add"
	}));
	lamps = /* @__PURE__ */ new Map();
	lit = [];
	overlay = null;
	room = null;
	mood = null;
	settings = {
		brightness: 1,
		reach: 6,
		roomDim: 0
	};
	enabled = !0;
	stopped = !1;
	stale = !0;
	refreshing = !1;
	drawing = !1;
	waiting = !1;
	brightest = 0;
	lastDraw = 0;
	constructor() {
		i().runners.prerender.add(this), i().runners.postrender.add(this);
	}
	configure(e) {
		this.settings = e, this.refresh();
	}
	setEnabled(e) {
		this.enabled = e, this.refresh();
	}
	addLamp(e, t) {
		this.lamps.has(e) || (this.lamps.set(e, {
			reversed: t,
			level: 0,
			state: -1,
			light: null
		}), this.refresh());
	}
	removeLamp(e) {
		this.lamps.delete(e) && this.refresh();
	}
	clear() {
		this.lamps.clear(), this.hide(), this.room?.destroy(), this.room = null;
	}
	destroy() {
		this.stopped = !0, i().runners.prerender.remove(this), i().runners.postrender.remove(this), this.clear(), this.overlay?.destroyed || this.overlay?.destroy();
		for (let e of [this.mapSprite, ...this.halos]) e.destroy();
		this.haloTexture.destroy(!0), this.map.destroy();
	}
	prerender({ container: e }) {
		e === s() && this.guard(() => this.drawRoom());
	}
	postrender({ container: e, target: t, transform: n }) {
		let { overlay: r, room: a } = this;
		e === a?.canvas.display && r?.visible && n && n !== e.localTransform && this.guard(() => i().render({
			container: r,
			target: t,
			clear: !1,
			transform: new b(1, 0, 0, 1, n.tx - e.x, n.ty - e.y)
		}));
	}
	refresh() {
		this.stale = !0, this.refreshing || (this.refreshing = !0, queueMicrotask(() => {
			this.refreshing = !1, this.guard(() => this.drawRoom());
		}));
	}
	guard(e) {
		if (!(this.drawing || this.stopped)) {
			this.drawing = !0;
			try {
				e();
			} catch (e) {
				this.stopped = !0, queueMicrotask(() => {
					throw e;
				}), this.hide();
			} finally {
				this.drawing = !1;
			}
		}
	}
	drawRoom() {
		let e = a(), t = e.activeRoomId, n = this.enabled && this.lamps.size > 0 ? e.getRoomInstanceRenderingCanvas(t, 1) : null;
		if (!n?.display) return this.hide();
		let r = this.fade(t);
		if (this.brightest === 0) return this.hide();
		this.show(n);
		let i = this.stale || p().lastCompositionFlushJobs > 0;
		(r || i || this.waiting || n.canvasUpdated) && (this.room?.canvas !== n && (this.room?.destroy(), this.room = new ce(n, t)), this.stale = !1, this.drawLight(this.room, n, t, i));
	}
	fade(e) {
		let t = performance.now(), n = Math.min((t - this.lastDraw) / le, .2), r = !1;
		this.lastDraw = t, this.brightest = 0;
		for (let [t, i] of this.lamps) {
			let a = this.find(e, t), o = a?.isReady && te(a, i.reversed) ? Math.min(i.level + n, 1) : Math.max(i.level - n, 0);
			o !== i.level && (r = !0), i.level = o, this.brightest = Math.max(this.brightest, o);
		}
		return r;
	}
	drawLight(e, t, n, r) {
		let { map: i, lit: a } = this, { brightness: o, reach: s, roomDim: c } = this.settings;
		e.update((e) => (this.lamps.get(e)?.level ?? 0) > .5), i.begin(e.spriteCount), a.length = 0, this.waiting = !1;
		for (let [r, c] of this.lamps) {
			if (a.length === 8) break;
			let l = c.level > 0 ? this.find(n, r) : null, u = l && e.shapeOf(l);
			if (!u) continue;
			let d = l.getState(0);
			c.level === 1 && c.state !== d && (ne(l) ? (c.light = A(l), c.state = d) : this.waiting = !0);
			let f = this.halos[a.length], p = c.light?.rise ?? 40, m = c.light?.color ?? Z, { display: h } = t, { scale: g } = e.projection;
			a.push(u), i.addLight(u.x, u.y, u.z + Math.max(p / 32, .3), s, m, o * ue * c.level, u.id), f.position.set(h.x + u.anchorX * h.scale.x, h.y + (u.anchorY - p * g) * h.scale.y), f.scale.set(Math.abs(h.scale.x) * g), f.tint = m, f.alpha = Math.min(de * o, 1) * c.level;
		}
		this.halos.forEach((e, t) => {
			e.visible = t < a.length;
		});
		let l = this.mood ? [
			this.mood.red,
			this.mood.green,
			this.mood.blue
		] : Z;
		i.setRoomLight(l, l.map((e) => Math.min(e, 1 - c * this.brightest))), e.addBlockers(i, a, s), e.addSprites(i), i.draw(t.display, e.width, e.height, r);
	}
	find(e, t) {
		return a().getRoomObject(e, t, c.FLOOR);
	}
	show({ master: e, display: t }) {
		(!this.overlay || this.overlay.destroyed) && (this.overlay = new _({
			eventMode: "none",
			label: "lampglow",
			visible: !1,
			children: [this.mapSprite, ...this.halos]
		})), this.overlay.parent !== e && e.addChildAt(this.overlay, e.getChildIndex(t) + 1), this.overlay.visible || (this.overlay.visible = !0, this.stale = !0);
		let n = e.filters ?? [], r = n.find(tt);
		r && (this.mood = r, this.stale = !0, e.filters = n.filter((e) => e !== r));
	}
	hide() {
		let { overlay: e, mood: t } = this;
		this.mood = null, e?.visible && e.parent && (e.visible = !1, t && Math.min(t.red, t.green, t.blue) < 1 && (e.parent.filters = [...e.parent.filters ?? [], t]));
	}
}, 
// src/messages.gen.ts
nt = ((e) => Object.freeze({ ...e }))({ lamps: Object.freeze({
	kind: "request",
	name: "lampglow.lamps"
}) }), rt = /* @__PURE__ */ ((e, t) => e[t])(globalThis.__voltSharedModules["react/jsx-runtime"], "jsx"), 
// src/index.tsx
it = 250, at = 5, $ = null, ot = {
	activate(e) {
		let t = $ = new Q(), n = /* @__PURE__ */ new Map(), r = /* @__PURE__ */ new Map(), i = /* @__PURE__ */ new Map(), s = 0, d = 0, p = null, m = (e, r) => {
			let i = n.get(r);
			(i === "lamp" || i === "reversed") && t.addLamp(e, i === "reversed");
		}, h = () => {
			p || i.size || !r.size || d === at || (p = e.timers.after(it * 4 ** d, () => void g()));
		}, g = async () => {
			let a = i = r;
			p = null, r = /* @__PURE__ */ new Map();
			let o = await e.messages.request(nt.lamps, {}).catch(() => null);
			if (a === i) {
				if (i = /* @__PURE__ */ new Map(), o?.room === s) {
					d = 0, t.configure({
						brightness: o.brightness / 100,
						reach: o.reach,
						roomDim: o.roomDim / 100
					});
					for (let e of o.lamps) n.set(e, "lamp");
					for (let e of o.reversedLamps) n.set(e, "reversed");
					for (let [e, t] of a) n.has(t) || n.set(t, "other"), m(e, t);
				} else d++, r = new Map([...a, ...r]);
				h();
			}
		}, _ = (e) => {
			p?.cancel(), p = null, r = /* @__PURE__ */ new Map(), i = /* @__PURE__ */ new Map(), s = e, d = 0, t.clear();
		}, v = (e, t) => {
			if (n.has(t)) return m(e, t);
			r.set(e, t), h();
		};
		e.events.on("room.entered", ({ roomId: e }) => {
			e !== s && _(e);
		}), e.events.on("room.left", () => _(0)), e.events.on("furni.removed", ({ id: e }) => {
			r.delete(e), i.delete(e), t.removeLamp(e);
		}), e.events.on("furni.placed", ({ id: e, kind: t, typeId: n }) => {
			t === "floor" && v(e, n);
		}), t.setEnabled(e.settings.get("light", !0)), s = o().viewerSession?.roomId ?? 0;
		let y = a().getSelectedRoomObjectData(s);
		for (let { id: e, model: t } of a().getRoomObjects(s, c.FLOOR)) (y?.operation !== l.OBJECT_PLACE || y.id !== e) && v(e, t.getValue(u.FURNITURE_TYPE_ID));
		e.settings.addTab({
			id: "lampglow.settings",
			label: "lampglow.settings",
			component: () => /* @__PURE__ */ rt(f, {
				checked: e.settings.use("light", !0),
				label: e.text("lampglow.settings.light"),
				onChange: (n) => {
					e.settings.set("light", n), t.setEnabled(n);
				}
			})
		});
	},
	deactivate() {
		$?.destroy(), $ = null;
	}
};
export { ot as default };
