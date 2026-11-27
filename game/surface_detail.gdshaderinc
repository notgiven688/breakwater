float surface_hash(vec2 p) {
    vec3 q = fract(p.xyx * vec3(0.1031, 0.1137, 0.1379));
    q += dot(q, q.yzx + 19.19);
    return fract((q.x + q.y) * q.z);
}

float surface_noise(vec2 p) {
    vec2 cell = floor(p);
    vec2 f = fract(p);
    f *= f * (3.0 - 2.0 * f);
    return mix(mix(surface_hash(cell), surface_hash(cell + vec2(1.0, 0.0)), f.x),
        mix(surface_hash(cell + vec2(0.0, 1.0)), surface_hash(cell + 1.0), f.x), f.y);
}

float surface_detail(vec2 p) {
    vec2 footprint = fwidth(p);
    return 1.0 - smoothstep(0.23, 0.80, max(footprint.x, footprint.y));
}

vec2 rain_ring(vec2 p, float time) {
    vec2 cell = floor(p);
    float seed = surface_hash(cell);
    vec2 center = vec2(surface_hash(cell + 9.5), surface_hash(cell - 4.2)) * 0.36 + 0.32;
    vec2 delta = fract(p) - center;
    float radius = length(delta);
    float age = fract(time * (0.56 + seed * 0.46) + seed);
    float wave = radius - age * 0.43;
    float crest = sin(wave * 82.0) * (1.0 - smoothstep(0.03, 0.12, abs(wave)));
    float fade = smoothstep(0.0, 0.16, age) * (1.0 - smoothstep(0.47, 1.0, age));
    fade *= 1.0 - smoothstep(0.24, 0.32, radius);
    return delta * (crest * fade / max(radius, 0.02));
}
