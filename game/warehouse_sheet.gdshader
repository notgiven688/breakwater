shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"

uniform sampler2D zinc_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D zinc_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D zinc_properties : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 face_axis = vec3(0.0, 1.0, 0.0);
uniform vec2 weather_offset;
varying flat vec3 sheet_normal;

void vertex() {
    sheet_normal = NORMAL;
}

float centered_repeat(float coordinate, float pitch) {
    return (fract(coordinate / pitch + 0.5) - 0.5) * pitch;
}

void fragment() {
    bool roof = face_axis.y > 0.5;
    float facing = dot(sheet_normal, face_axis);
    float broad_face = step(0.5, abs(facing));
    bool roof_top = roof && facing > 0.5;
    vec2 weather_uv = UV + weather_offset;
    vec2 zinc_uv = weather_uv * 0.86;
    vec3 zinc = texture(zinc_albedo, zinc_uv).rgb;
    vec3 properties = texture(zinc_properties, zinc_uv).rgb;
    float grain = dot(zinc, vec3(0.21, 0.72, 0.07));
    float pitting = texture(zinc_normal, zinc_uv).g - 0.5;

    // Roof pans have wide raised seams; the wall sheets have closer pressed ribs.
    float pitch = roof ? 0.54 : 0.36;
    float across = centered_repeat(UV.x, pitch);
    float shoulder = roof ? 0.055 : 0.086;
    float dx = max(fwidth(UV.x), 0.001);
    float dy = max(fwidth(UV.y), 0.001);
    float flank = max(roof ? 0.022 : 0.025, dx);
    float rib_detail = broad_face * (1.0 - smoothstep(pitch * 0.14, pitch * 0.50, dx));
    float crown = 1.0 - smoothstep(shoulder - flank, shoulder + flank, abs(across));
    float slope = sign(across) * (1.0 - smoothstep(0.0, flank * 1.6, abs(abs(across) - shoulder)));
    float fold_shadow = (1.0 - smoothstep(0.0, flank * 1.3, abs(abs(across) - shoulder - flank))) * rib_detail;

    float sheet_width = pitch * (roof ? 2.0 : 3.0);
    float side_lap = abs(centered_repeat(UV.x + pitch * 0.5, sheet_width));
    float side_seam = 1.0 - smoothstep(0.006, 0.022 + dx, side_lap);
    side_seam *= 1.0 - smoothstep(0.02, 0.12, dx);
    float lap_y = centered_repeat(UV.y + 1.47, 2.94);
    float end_seam = (1.0 - smoothstep(0.009, 0.034 + dy, abs(lap_y))) *
        (1.0 - smoothstep(0.035, 0.16, dy)) * float(roof);

    float sheet = floor((UV.x + pitch * 0.5) / sheet_width + 0.5);
    float panel_tone = surface_hash(vec2(sheet, 0.0) + weather_offset);
    float clouds = surface_noise(weather_uv * vec2(1.6, 1.05));
    float runoff = surface_noise(weather_uv * vec2(13.0, 0.94));
    float streaks = smoothstep(0.48, 0.86, runoff) * smoothstep(0.25, 0.77, clouds);
    float wear = smoothstep(0.16, 0.78, clouds * 0.65 + grain * 0.65);
    float oxide = smoothstep(0.49, 0.73, clouds * 0.53 + runoff * 0.32 + fold_shadow * 0.18);

    vec2 screw = vec2(centered_repeat(UV.x - (roof ? 0.117 : 0.0), pitch),
        roof ? lap_y - 0.083 : centered_repeat(UV.y - 0.33, 1.17));
    float screw_distance = length(screw);
    float screw_pixel = max(dx, dy);
    float screw_detail = broad_face * (1.0 - smoothstep(0.018, 0.065, screw_pixel));
    float washer = (1.0 - smoothstep(0.022, 0.025 + screw_pixel, screw_distance)) * screw_detail;
    float head = (1.0 - smoothstep(0.012, 0.014 + screw_pixel, screw_distance)) * screw_detail;
    float rust_tail = (1.0 - smoothstep(0.011, 0.037, abs(screw.x))) *
        smoothstep(-0.025, 0.01, screw.y) * (1.0 - smoothstep(0.055, 0.27, screw.y)) * screw_detail;

    vec3 paint = roof_top ? vec3(0.102, 0.150, 0.183) :
        (roof ? vec3(0.232, 0.267, 0.275) : vec3(0.125, 0.222, 0.233));
    vec3 faded = roof ? vec3(0.390, 0.425, 0.419) : vec3(0.311, 0.347, 0.318);
    vec3 finish = mix(paint, faded, wear * 0.47 + panel_tone * 0.21);
    finish *= (0.77 + grain * 0.57) * (1.0 - streaks * 0.26);
    finish *= 1.0 + (crown - 0.3) * 0.22 * rib_detail - fold_shadow * 0.25;
    float seam = broad_face * max(side_seam, end_seam);
    finish *= 1.0 - seam * 0.49;
    finish = mix(finish, vec3(0.151, 0.071, 0.036), max(oxide * 0.62, rust_tail * 0.55));
    finish = mix(finish, vec3(0.046, 0.052, 0.050), washer * 0.83);
    finish = mix(finish, vec3(0.278, 0.293, 0.279), head);
    ALBEDO = mix(vec3(0.143, 0.162, 0.163) * (0.78 + grain * 0.52), finish, broad_face);

    float wet = roof_top ? (0.30 + streaks * 0.48) * (1.0 - oxide * 0.72) : streaks * 0.28;
    METALLIC = clamp((roof ? 0.51 : 0.29) + grain * 0.30 - oxide * 0.30 + head * 0.28, 0.0, 0.88);
    ROUGHNESS = mix(mix(0.40, 0.69, properties.g) + oxide * 0.15, 0.23, wet);
    SPECULAR = 0.48;
    AO = 1.0 - seam * 0.28 - fold_shadow * 0.17;
    CLEARCOAT = wet * 0.45;
    CLEARCOAT_ROUGHNESS = 0.28;
    vec2 screw_bump = screw / max(screw_distance, 0.009) * (washer - head * 0.55) * 0.24;
    vec2 relief = vec2(slope * rib_detail * (roof ? 0.63 : 0.58), pitting * 0.28) + screw_bump;
    NORMAL_MAP = vec3(0.5 + relief * 0.5, 1.0);
    NORMAL_MAP_DEPTH = 0.92;
}
