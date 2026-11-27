shader_type spatial;

uniform vec2 size;

float hash21(vec2 p) {
    return fract(sin(dot(p, vec2(73.1, 13.27))) * 43758.54);
}

void fragment() {
    vec2 p = UV * size;
    float band = step(0.50, fract(3.68 * (p.y + p.x * 0.72)));
    float scratch = hash21(floor(p * vec2(365.0, 214.0)));
    float worn = smoothstep(0.76, 1.0, hash21(floor(p * 32.0))) * scratch;
    vec3 paint = mix(vec3(0.032, 0.037, 0.041), vec3(0.58, 0.30, 0.069), band);
    ALBEDO = mix(paint * (0.82 + scratch * 0.19), vec3(0.28, 0.24, 0.18), worn * 0.53);
    ROUGHNESS = 0.65 + scratch * 0.16;
    METALLIC = worn * 0.34;
}
