shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"

uniform vec3 paint_base = vec3(0.045, 0.057, 0.066);
uniform float enamel : hint_range(0.0, 1.0) = 0.38;

void fragment() {
    float patina = surface_noise(UV * 2.9 + vec2(13.3, 6.7));
    float streak = surface_noise(UV * vec2(24.0, 2.7) + vec2(6.1, 7.4));
    float runoff = smoothstep(0.64, 0.92, streak) * surface_noise(UV * vec2(2.2, 3.9));
    vec2 pores_uv = UV * 103.0;
    float pores = surface_noise(pores_uv);
    float speckle = surface_detail(pores_uv);
    float chips = smoothstep(0.70, 0.88, surface_noise(UV * vec2(44.0, 71.0))) *
        smoothstep(0.53, 0.84, patina) * (0.63 + pores * 0.37);
    float chip_edge = smoothstep(0.10, 0.32, chips);
    vec3 finish = paint_base * (0.78 + patina * 0.30 - runoff * 0.16 + (pores - 0.5) * 0.095 * speckle);
    vec3 primer = mix(vec3(0.12, 0.054, 0.025), vec3(0.17, 0.18, 0.17), pores);
    ALBEDO = mix(finish, primer, chip_edge * 0.67);
    METALLIC = mix(mix(0.37, 0.16, enamel), 0.70, chip_edge);
    ROUGHNESS = clamp(mix(0.52, 0.285, enamel) + patina * 0.12 + runoff * 0.18 + chip_edge * 0.15, 0.18, 0.86);
    SPECULAR = mix(0.39, 0.51, enamel);
    CLEARCOAT = enamel * (1.0 - chip_edge * 0.85 - runoff * 0.28);
    CLEARCOAT_ROUGHNESS = mix(0.31, 0.10, enamel) + runoff * 0.13;
    float gloss = 0.013 * speckle * (1.0 - chip_edge);
    vec2 orange_peel = vec2(pores - 0.5, surface_noise(pores_uv + 18.7) - 0.5);
    NORMAL_MAP = vec3(vec2(0.5) + orange_peel * gloss + vec2(runoff - 0.25, 0.0) * 0.014, 1.0);
    NORMAL_MAP_DEPTH = 0.64;
}
