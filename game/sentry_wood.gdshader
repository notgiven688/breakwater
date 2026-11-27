shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"

uniform sampler2D grain_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D grain_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D grain_properties : filter_linear_mipmap_anisotropic, repeat_disable;
varying vec3 part_point;
varying vec3 part_normal;
varying flat mat3 view_normal_basis;

void vertex() {
    part_point = VERTEX;
    part_normal = NORMAL;
    view_normal_basis = MODELVIEW_NORMAL_MATRIX;
}

void fragment() {
    vec3 wood_normal = normalize(part_normal);
    float seed = UV2.x;
    float blend_side = smoothstep(0.14, 0.86, abs(wood_normal.x) /
        max(abs(wood_normal.x) + abs(wood_normal.z), 0.001));
    float end_grain = smoothstep(0.57, 0.94, abs(wood_normal.y));

    // The source grain runs across the photo. Map it along the bone's Y axis and
    // stay within a single board, away from the gaps and nail holes.
    float along = part_point.y * 0.93;
    vec2 across = part_point.xz / (vec2(1.0) + 3.0 * abs(part_point.xz));
    vec2 front_uv = vec2(0.38 + seed * 0.10 + along, 0.288 + across.x * 0.24);
    vec2 side_uv = vec2(0.52 - seed * 0.11 - along * 0.83, 0.280 + across.y * 0.24);
    vec3 grain = mix(texture(grain_albedo, front_uv).rgb, texture(grain_albedo, side_uv).rgb, blend_side);
    float source_tone = dot(grain, vec3(0.28, 0.54, 0.18));
    vec2 fiber_axis = vec2(part_point.x + part_point.z * 0.64, part_point.y);
    float drift = 0.014 * (surface_noise(fiber_axis * vec2(9.0, 5.2) + seed * 7.0) - 0.5);
    vec2 bands = vec2((fiber_axis.x + drift) * 87.0, fiber_axis.y * 3.9) + seed * 19.0;
    float streak = (surface_noise(bands) - 0.5) * surface_detail(bands);
    vec2 strands = bands * vec2(3.1, 1.88) + vec2(17.2, 9.4);
    float fiber = (surface_noise(strands) - 0.5) * surface_detail(strands);
    float tone = clamp(0.56 + (source_tone - 0.19) * 2.15 + streak * 0.53 + fiber * 0.20, 0.0, 1.0);
    vec3 side_wood = mix(vec3(0.157, 0.058, 0.021), vec3(0.599, 0.323, 0.126), tone);
    side_wood *= 0.96 + grain * 0.23;

    vec2 crosscut = part_point.xz + vec2(0.016 + seed * 0.018, -0.021 + seed * 0.011);
    float edge_radius = length(crosscut * vec2(1.0, 0.78));
    float ripple = surface_noise(crosscut * 28.0 + seed * 7.0);
    float period = edge_radius * 510.0 + ripple * 3.9 + seed * 13.0;
    float rings = smoothstep(0.30, 0.87, sin(period));
    rings = mix(rings, 0.42, smoothstep(1.0, 3.0, fwidth(period)));
    float pores = surface_noise(crosscut * 317.0 + seed * 12.0);
    float cut_tone = clamp(0.80 - rings * 0.37 + (pores - 0.5) * 0.12 + (ripple - 0.5) * 0.17, 0.0, 1.0);
    vec3 cut_wood = mix(vec3(0.141, 0.058, 0.023), vec3(0.381, 0.212, 0.093), cut_tone);
    ALBEDO = mix(side_wood, cut_wood, end_grain);

    vec2 front_relief = texture(grain_normal, front_uv).rg * 2.0 - 1.0;
    vec2 side_relief = texture(grain_normal, side_uv).rg * 2.0 - 1.0;
    vec3 relief = mix(vec3(front_relief.y, front_relief.x, 0.0),
        vec3(0.0, -side_relief.x, side_relief.y), blend_side);
    NORMAL = normalize(NORMAL + view_normal_basis * relief * (0.16 * (1.0 - end_grain)));
    float board_roughness = mix(texture(grain_properties, front_uv).g,
        texture(grain_properties, side_uv).g, blend_side);
    ROUGHNESS = mix(0.32 + 0.25 * board_roughness, 0.66 - cut_tone * 0.10, end_grain);
    SPECULAR = 0.34;
    CLEARCOAT = (1.0 - end_grain) * 0.15;
    CLEARCOAT_ROUGHNESS = 0.31;
}
