shader_type spatial;

uniform vec4 ink : source_color = vec4(0.29, 0.32, 0.35, 1.0);
uniform float rubber;
uniform float roughness = 0.90;

float hash21(vec2 p) {
    return fract(sin(dot(p, vec2(69.1, 291.7))) * 43758.54);
}

void fragment() {
    vec2 weave = UV * vec2(170.0, 232.0);
    float stitch = sin(weave.x * 6.28 + sin(weave.y * 3.14) * 2.0) *
        sin(weave.y * 6.28 + sin(weave.x * 3.14) * 2.0);
    float pores = hash21(floor(UV * vec2(203.0, 177.0)));
    float seam = 1.0 - smoothstep(0.0, 0.024, abs(UV.x - 0.41 - sin(UV.y * 6.28) * 0.024));
    float welt = 1.0 - smoothstep(0.001, 0.019, abs(UV.y - 0.56));
    float worn = (0.86 + UV.y * 0.17 + pores * 0.13 + stitch * (1.0 - rubber) * 0.13);
    ALBEDO = ink.rgb * (worn * (1.0 - seam * 0.20) + welt * 0.26);
    ROUGHNESS = clamp(roughness + stitch * 0.06 + pores * 0.08 - welt * 0.15, 0.0, 1.0);
    SPECULAR = 0.25 + rubber * 0.24;
}
