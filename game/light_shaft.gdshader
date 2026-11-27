shader_type spatial;
render_mode unshaded, blend_add, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

#include "res://surface_detail.gdshaderinc"

uniform sampler2D opaque_depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec4 tint : source_color = vec4(0.51, 0.76, 1.0, 1.0);
uniform float strength = 0.14;
uniform float pane_dividers = 0.0;
global uniform float rain_time;

varying vec3 local_point;
varying flat vec3 local_camera;

void vertex() {
    local_point = VERTEX;
    local_camera = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
}

void fragment() {
    vec3 ray = local_point - local_camera;
    vec3 safe_ray = mix(vec3(0.00001), ray, greaterThan(abs(ray), vec3(0.00001)));
    vec3 a = (-vec3(1.0) - local_camera) / safe_ray;
    vec3 b = ( vec3(1.0) - local_camera) / safe_ray;
    vec3 entries = min(a, b);
    vec3 exits = max(a, b);
    float start = max(0.0, max(max(entries.x, entries.y), entries.z));
    float end = min(min(exits.x, exits.y), exits.z);

    float depth = texture(opaque_depth, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
    vec4 surface = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    end = min(end, (-surface.z / surface.w) / max(-VERTEX.z, 0.001));
    if (end <= start) discard;

    float density = 0.0;
    const int taps = 9;
    float step_length = (end - start) / float(taps);
    for (int tap = 0; tap < taps; tap++) {
        vec3 point = local_camera + ray * (start + (float(tap) + 0.5) * step_length);
        float travel = (1.0 - point.z) * 0.5;
        vec2 aperture = point.xy / mix(0.67, 0.95, travel);
        float edge = 1.0 - smoothstep(0.54, 1.02, max(abs(aperture.x), abs(aperture.y)));
        float ribs = abs(fract(aperture.x * 1.5 + 0.5) - 0.5);
        float panel = mix(1.0, mix(0.25, 1.0, smoothstep(0.027, 0.14, ribs)), pane_dividers);
        vec2 flow = point.xy * 4.6 + vec2(point.z * 0.74, point.z * 0.93 - rain_time * 0.28);
        float haze = surface_noise(flow);
        float vertical_fade = smoothstep(0.0, 0.055, travel) * (1.0 - smoothstep(0.55, 1.0, travel));
        density += edge * panel * vertical_fade * mix(0.75, 1.20, haze);
    }
    float path = step_length * length(VERTEX);
    float scatter = min(0.16, (1.0 - exp(-density * path * strength)) * 0.65);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    ALBEDO = tint.rgb * scatter;
    ALPHA = 1.0;
#else
    ALBEDO = tint.rgb * 1.29;
    ALPHA = scatter;
#endif
}
