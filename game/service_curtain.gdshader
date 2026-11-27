shader_type spatial;
render_mode blend_mix, cull_disabled;

uniform float strip_offset = 0.0;
// One normal per vertex in the 7 by 12 grid.
uniform vec3 point_normals[84];

void vertex() {
    NORMAL = point_normals[VERTEX_ID];
}

void fragment() {
    vec3 n = normalize(NORMAL);
    NORMAL = dot(n, VIEW) < 0.0 ? -n : n;

    // The strips follow the UVs of the deforming cloth.
    float bands = UV.x * 6.0;
    float strip = min(floor(bands), 5.0) + strip_offset;
    float across = fract(bands);
    float footprint = fwidth(bands);
    float edge_distance = min(min(across, 1.0 - across), abs(across - 0.09));
    float edge = 1.0 - smoothstep(0.008, 0.031 + footprint * 0.5, edge_distance);
    edge *= 1.0 - smoothstep(0.05, 0.20, footprint);
    float overlap = 1.0 - smoothstep(0.075, 0.105, across);
    float grazing = pow(1.0 - max(0.0, dot(NORMAL, VIEW)), 2.2);
    float streak = pow(0.5 + 0.5 * sin(across * 117.0 + strip * 1.9 + UV.y * 2.1), 11.0);
    streak *= 1.0 - smoothstep(0.009, 0.035, footprint);
    float hem = smoothstep(0.91, 1.0, UV.y);
    float tint = 0.49 + 0.12 * sin(strip * 1.39);

    ALBEDO = mix(vec3(0.11, 0.26, 0.28), vec3(0.18, 0.43, 0.51), tint + edge * 0.26);
    EMISSION = vec3(0.033, 0.095, 0.121) * (0.68 + edge + grazing * 0.56);
    ROUGHNESS = 0.19 + streak * 0.22 + hem * 0.33;
    SPECULAR = 0.84;
    ALPHA = clamp(0.27 + grazing * 0.38 + edge * 0.31 + overlap * 0.10 + streak * 0.065 + hem * 0.09, 0.0, 0.93);
}
