shader_type spatial;

#include "res://surface_detail.gdshaderinc"

void fragment() {
    float shoulder = abs(UV.y - 0.5);
    float road = 1.0 - smoothstep(0.22, 0.35, shoulder);
    float ribs = 1.0 - smoothstep(0.025, 0.075, abs(fract(UV.y * 7.0 + 0.14) - 0.5));
    float pitch = UV.x * 52.0 + shoulder * 5.6;
    float crosscut = 1.0 - smoothstep(0.070, 0.16, abs(fract(pitch) - 0.5));
    float tread = max(ribs, crosscut * 0.68) * road * surface_detail(vec2(pitch, UV.y * 7.0));
    float grain = surface_noise(UV * vec2(368.0, 101.0));
    float salt = surface_noise(UV * vec2(38.0, 10.0));
    ALBEDO = mix(vec3(0.026, 0.029, 0.032), vec3(0.078, 0.076, 0.066), salt * (0.20 + road * 0.31));
    ALBEDO *= 0.9 + grain * 0.17 - tread * 0.59;
    ROUGHNESS = 0.77 + grain * 0.12 + tread * 0.060;
    SPECULAR = 0.24;
    NORMAL_MAP = vec3(0.5 + (fract(pitch) - 0.5) * crosscut * road * 0.37,
        0.5 + (fract(UV.y * 7.0 + 0.14) - 0.5) * ribs * road * 0.30, 1.0);
    NORMAL_MAP_DEPTH = 0.60;
}
