shader_type spatial;
render_mode depth_draw_never, cull_front, depth_test_disabled, shadows_disabled;

#include "res://surface_detail.gdshaderinc"

uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec4 chips : source_color;
uniform float scorch_strength = 0.0;
uniform float scorch_seed = 0.0;

varying flat mat4 world_to_scar;

void vertex() {
    world_to_scar = inverse(MODEL_MATRIX);
}

void fragment() {
    float depth = texture(scene_depth, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
    vec4 hit = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    vec4 world_hit = INV_VIEW_MATRIX * vec4(hit.xyz / hit.w, 1.0);
    vec3 p = (world_to_scar * world_hit).xyz;
    vec3 projector_normal = normalize(transpose(mat3(world_to_scar))[2]);
    vec3 face_normal = cross(dFdx(world_hit.xyz), dFdy(world_hit.xyz));
    if (abs(p.z) >= 1.0 || length(p.xy) >= 1.0) discard;

    float depth_fade = 1.0 - smoothstep(0.61, 1.0, abs(p.z));
    NORMAL = normalize(mat3(VIEW_MATRIX) * projector_normal);
    ROUGHNESS = 0.88;
    if (scorch_strength > 0.0) {
        float alignment = abs(dot(face_normal, projector_normal)) / max(length(face_normal), 0.00000001);
        vec2 q = p.xy * vec2(0.96, 1.12);
        float coarse = surface_noise(q * 7.0 + scorch_seed);
        float flecks = surface_noise(q * 49.0 + scorch_seed);
        float edge = length(q) + (coarse - 0.45) * 0.31;
        float charred = (1.0 - smoothstep(0.13, 0.66, edge)) * (0.76 + flecks * 0.24);
        float soot = (1.0 - smoothstep(0.35, 0.94, edge)) * (0.38 + coarse * 0.49);
        ALBEDO = mix(vec3(0.079, 0.047, 0.031), vec3(0.015, 0.012, 0.010), charred);
        ROUGHNESS = 0.97;
        ALPHA = max(charred, soot * 0.71) * scorch_strength * depth_fade * smoothstep(0.48, 0.78, alignment);
    } else {
        float grit = surface_noise(p.xy * 52.0);
        float shape = length(p.xy * vec2(0.95, 1.10)) + (surface_noise(p.xy * 11.0) - 0.5) * 0.37;
        float pit = 1.0 - smoothstep(0.25, 0.45, shape);
        float rim = smoothstep(0.25, 0.43, shape) * (1.0 - smoothstep(0.49, 0.68, shape));
        float flakes = smoothstep(0.70, 0.84, surface_noise(p.xy * 35.0)) * (1.0 - smoothstep(0.64, 0.94, shape));
        if (max(pit, max(rim, flakes)) < 0.01) discard;

        ALBEDO = mix(vec3(0.028, 0.023, 0.020), chips.rgb * (0.40 + grit * 0.49), max(rim, flakes));
        ALPHA = max(pit * 0.86, max(rim * grit * 0.73, flakes * 0.50)) * depth_fade;
    }
}
