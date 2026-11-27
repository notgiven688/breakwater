shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"

uniform sampler2D concrete : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D properties : filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tex_scale = 0.53;
global uniform float rain_time;
varying vec3 world_position;
varying vec3 world_normal;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_normal = MODEL_NORMAL_MATRIX * NORMAL;
}

void fragment() {
    vec2 p = world_position.xz;
    float openness = max(smoothstep(10.3, 14.5, abs(p.x)), max(smoothstep(10.3, 15.5, -p.y), smoothstep(12.7, 17.4, p.y)));
    float shed = smoothstep(27.3, 30.7, p.x) * (1.0 - smoothstep(46.0, 46.9, p.x)) *
        smoothstep(-8.5, -6.8, p.y) * (1.0 - smoothstep(10.7, 12.6, p.y));
    openness *= 1.0 - shed * 0.89;
    float basin = surface_noise(p * vec2(0.25, 0.39) + vec2(3.1, 5.6)) * 0.70 +
        surface_noise(p * 0.82) * 0.23 + surface_noise(p * 2.71) * 0.07;
    float top = smoothstep(0.65, 0.92, world_normal.y);
    float damp = smoothstep(0.48 - openness * 0.22, 0.61 - openness * 0.22, basin) * top;
    float pool = smoothstep(0.66 - openness * 0.23, 0.719 - openness * 0.23, basin) * top;
    vec2 tex_uv = UV * tex_scale;
    vec3 stone = texture(concrete, tex_uv).rgb;
    vec3 arm = texture(properties, tex_uv).rgb;
    ALBEDO = stone * mix(vec3(0.91, 0.92, 0.93), vec3(0.47, 0.55, 0.60), damp);
    ALBEDO *= 1.0 - pool * 0.14;
    ROUGHNESS = mix(mix(max(arm.g * 0.86, 0.54), 0.36, damp), 0.085, pool);
    SPECULAR = mix(0.27, 0.55, damp) + pool * 0.09;
    AO = mix(arm.r, 1.0, 0.21 + pool * 0.48);
    CLEARCOAT = damp * 0.19 + pool * 0.67;
    CLEARCOAT_ROUGHNESS = mix(0.24, 0.075, pool);

    vec2 rain_uv = p * 3.32;
    float ripple_detail = surface_detail(rain_uv);
    vec2 ripple = vec2(0.0);
    if (openness * pool * ripple_detail > 0.04) {
        ripple = rain_ring(rain_uv, rain_time) + rain_ring(rain_uv * 0.78 + vec2(17.3, 37.6), rain_time + 0.65);
        ripple *= openness * ripple_detail * 0.087;
    }
    vec3 mapped = texture(normal_tex, tex_uv).rgb;
    NORMAL_MAP = mix(mapped, vec3(vec2(0.5) + ripple, 1.0), damp * 0.24 + pool * 0.71);
    NORMAL_MAP_DEPTH = 0.75;
}
