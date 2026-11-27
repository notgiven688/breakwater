shader_type spatial;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
render_mode skip_vertex_transform, unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;
#else
render_mode skip_vertex_transform, blend_add, depth_draw_never, cull_disabled, specular_disabled, fog_disabled, ambient_light_disabled;
#endif

#include "res://surface_detail.gdshaderinc"

global uniform float rain_time;
global uniform vec3 wind_travel;
global uniform vec3 wind_velocity;
uniform vec3 field_center;
uniform vec3 field_size = vec3(1.0);
uniform float air_speed = 0.5;
uniform bool floor_drift = false;

varying flat vec3 particle;

void vertex() {
    vec4 seed = INSTANCE_CUSTOM;
    vec3 start = MODEL_MATRIX[3].xyz - field_center;
    float phase = rain_time * mix(0.73, 1.34, seed.g) + seed.r * 6.283185;
    vec3 eddy = vec3(sin(phase), cos(phase * 0.76 + seed.b * 5.1), sin(phase * 0.61 + seed.a * 6.1));
    eddy *= floor_drift ? vec3(0.28, 0.032, 0.36) : vec3(0.33, 0.20, 0.42);
    vec3 cell = fract((start + wind_travel * air_speed + eddy) / field_size + 0.5);
    vec3 center = field_center + (cell - 0.5) * field_size;
    vec3 view_center = (VIEW_MATRIX * vec4(center, 1.0)).xyz;

    vec2 flow = (mat3(VIEW_MATRIX) * wind_velocity).xy;
    float screen_wind = length(flow);
    vec2 along = flow / max(0.001, screen_wind);
    vec2 axis = screen_wind > 0.001 ? along : vec2(1.0, 0.0);
    vec2 across = vec2(-axis.y, axis.x);
    float size = floor_drift ? mix(0.34, 1.08, seed.g) : mix(0.008, 0.024, seed.g * seed.g);
    float stretch = 1.0 + (floor_drift ? 0.16 : 0.34) * screen_wind * air_speed;
    float thickness = floor_drift ? 0.17 : 1.0;
    VERTEX = view_center + vec3((axis * VERTEX.x * stretch + across * VERTEX.y * thickness) * size, 0.0);
    NORMAL = vec3(0.0, 0.0, 1.0);

    vec3 edge = smoothstep(vec3(0.0), vec3(0.10), min(cell, 1.0 - cell));
    float distance_to_eye = length(view_center);
    float fade = smoothstep(0.74, 1.95, distance_to_eye) * (1.0 - smoothstep(12.0, 26.0, distance_to_eye));
    particle = vec3(edge.x * edge.y * edge.z * fade, seed.b, seed.a);
}

void fragment() {
    vec2 point = UV * 2.0 - 1.0;
    float radius = dot(point, point);
    if (radius >= 1.0) discard;
    float edge = 1.0 - smoothstep(0.06, 1.0, radius);
    float weight = edge * edge * mix(0.40, 0.86, particle.y);
    if (floor_drift) {
        vec2 flow = point * vec2(2.7, 1.7) + vec2(particle.z * 19.0 - rain_time * 0.38, particle.y * 23.7);
        float shape = surface_noise(flow) * 0.72 + surface_noise(flow * 2.48 + 4.15) * 0.28;
        weight = edge * smoothstep(0.37, 0.78, shape) * 0.085;
    }
    vec3 tint = mix(vec3(0.52, 0.49, 0.42), vec3(0.75, 0.69, 0.55), particle.z);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    // Scale additive color directly in the Compatibility renderer.
    ALBEDO = tint * vec3(0.52, 0.62, 0.74) * weight * particle.x * (floor_drift ? 0.53 : 0.68);
    ALPHA = 1.0;
#else
    ALBEDO = tint;
    EMISSION = ALBEDO * (floor_drift ? 0.038 : 0.12);
    ALPHA = weight * particle.x;
#endif
}

#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
void light() {
    float scatter = 0.34 + 0.66 * pow(max(dot(-LIGHT, VIEW), 0.0), 2.0);
    DIFFUSE_LIGHT += ALBEDO * LIGHT_COLOR * (scatter / PI) * ATTENUATION;
}
#endif
