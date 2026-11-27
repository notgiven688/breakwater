shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"
global uniform float rain_time;

void fragment() {
    vec3 normal = normalize(NORMAL);
    float fresnel = pow(1.0 - max(0.0, dot(normal, VIEW)), 4.0);
    vec2 streak_uv = UV * vec2(14.4, 2.6);
    float runoff = smoothstep(0.67, 0.93, surface_noise(streak_uv));
    vec2 drop_uv = UV * vec2(18.0, 5.1);
    float drops = surface_detail(drop_uv) * smoothstep(0.65, 0.9,
        surface_noise(drop_uv - vec2(0.0, rain_time * 0.17)));
    ALBEDO = mix(vec3(0.017, 0.026, 0.031), vec3(0.042, 0.065, 0.081), fresnel);
    METALLIC = 0.14;
    SPECULAR = 0.85;
    ROUGHNESS = 0.105 + runoff * 0.15 + drops * 0.085;
    CLEARCOAT = 0.84;
    CLEARCOAT_ROUGHNESS = 0.10 + runoff * 0.12;
    NORMAL_MAP = vec3(0.5 + (runoff - drops) * 0.032, 0.5 + drops * 0.016, 1.0);
    NORMAL_MAP_DEPTH = 0.65;
}
