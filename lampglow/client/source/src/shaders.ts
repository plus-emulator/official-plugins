export const MAX_LIGHTS = 8;
export const MAX_BLOCKERS = 32;
export const TEXTURE_SLOTS = 8;

/** `unlit` keeps the light of the room, and `lamp` always shows at full brightness. */
export const Surface = { flat: 0, box: 1, body: 2, unlit: 3, lamp: 4 } as const;

export type SurfaceKind = (typeof Surface)[keyof typeof Surface];

const slots = Array.from({ length: TEXTURE_SLOTS }, (_, slot) => slot);

export const VERTEX = `#version 300 es
in vec2 aPosition;
in vec2 aUV;
in vec4 aSurface;
in vec3 aShape;
in vec3 aSprite;
in vec2 aLocal;

out vec2 vUV;
out vec2 vLocal;
flat out vec4 vSurface;
flat out vec3 vShape;
flat out vec3 vSprite;

uniform mat3 uProjectionMatrix;
uniform mat3 uWorldTransformMatrix;
uniform mat3 uTransformMatrix;

void main(void)
{
    gl_Position = vec4((uProjectionMatrix * uWorldTransformMatrix * uTransformMatrix * vec3(aPosition, 1.0)).xy, 0.0, 1.0);

    vUV = aUV;
    vLocal = aLocal;
    vSurface = aSurface;
    vShape = aShape;
    vSprite = aSprite;
}`;

/**
 * Draws the light map: the colour that each pixel of the room is multiplied with.
 *
 * Finds the point of the room and the direction of the surface behind each pixel, then adds the light of every lamp that reaches it.
 * A step along VIEW stays on the same pixel, so a pixel is a line through the room, and the shape of the object picks the point on it.
 * Lengths are in tiles on every axis. A room height unit is shorter than a tile, see HEIGHT_UNIT in shapes.ts.
 */
export const FRAGMENT = `#version 300 es
precision highp float;

in vec2 vUV;
in vec2 vLocal;
flat in vec4 vSurface;
flat in vec3 vShape;
flat in vec3 vSprite;

out vec4 finalColor;

${slots.map((slot) => `uniform sampler2D uTexture${slot};`).join('\n')}
uniform highp sampler2D uBlockers;
uniform float uLightCount;
uniform float uBlockerCount;
uniform vec3 uRoomLight;
uniform vec3 uDimLight;
uniform vec4 uLights[${MAX_LIGHTS}];
uniform vec4 uColors[${MAX_LIGHTS}];

const vec3 VIEW = vec3(1.0, 1.0, 0.8165);
const vec3 RIGHT = vec3(0.7071, -0.7071, 0.0);
const vec3 FRONT = vec3(0.7071, 0.7071, 0.0);
const float TILE = 45.255;
const float HEIGHT = 39.19;

float spriteAlpha()
{
    int slot = int(vSprite.x + 0.5);
${slots.map((slot) => `    if(slot == ${slot}) return textureLod(uTexture${slot}, vUV, 0.0).a;`).join('\n')}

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

    for(int index = 0; index < ${MAX_BLOCKERS}; index++)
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

    if(kind >= ${Surface.unlit})
    {
        finalColor = vec4((kind == ${Surface.lamp}) ? vec3(1.0) : uRoomLight, 1.0);

        return;
    }

    vec3 base = vec3((vLocal.x / 64.0) + (vLocal.y / 32.0), (vLocal.y / 32.0) - (vLocal.x / 64.0), 0.0);
    vec3 point;
    vec3 normal;

    if(kind == ${Surface.box})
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
    else if(kind == ${Surface.body})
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

    for(int index = 0; index < ${MAX_LIGHTS}; index++)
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
}`;
