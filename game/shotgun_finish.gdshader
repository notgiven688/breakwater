shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"

uniform sampler2D palette : source_color, filter_nearest, repeat_disable;
uniform bool polymer = false;
varying vec3 model_point;

void vertex() {
    model_point = VERTEX;
}

void fragment() {
    vec3 original = texture(palette, UV).rgb;
    float value = dot(original, vec3(0.2126, 0.7152, 0.0722));
    float chroma = max(original.r, max(original.g, original.b)) - min(original.r, min(original.g, original.b));
    float accent = smoothstep(0.10, 0.38, chroma);
    float steel = smoothstep(0.018, 0.19, value);
    vec2 surface = vec2(model_point.x + 0.67 * model_point.y, model_point.z);
    vec2 tool_lines = surface * vec2(1320.0, 72.0);
    float grain = (surface_noise(tool_lines) - 0.5) * surface_detail(tool_lines);
    float wear = surface_noise(surface * vec2(121.0, 28.0));
    float scuffs = smoothstep(0.70, 0.93, surface_noise(surface * vec2(530.0, 37.0)))
        * smoothstep(0.42, 0.85, wear) * (0.22 + steel * 0.78);

    if (polymer) {
        vec2 pebbles = surface * 670.0;
        float stipple = (surface_noise(pebbles) - 0.5) * surface_detail(pebbles);
        ALBEDO = vec3(0.026, 0.032, 0.034) * (1.0 + stipple * 0.38);
        METALLIC = 0.0;
        ROUGHNESS = 0.73 + stipple * 0.12;
        SPECULAR = 0.34;
    } else {
        vec3 oxide = mix(vec3(0.031, 0.040, 0.048), vec3(0.22, 0.249, 0.28), steel);
        vec3 finish = mix(oxide, vec3(0.40, 0.44, 0.47), scuffs);
        ALBEDO = mix(finish * (0.92 + wear * 0.16 + grain * 0.24), original, accent);
        METALLIC = mix(mix(0.74, 0.94, steel), 0.15, accent);
        ROUGHNESS = clamp(mix(0.39, 0.22, steel) + grain * 0.12 + wear * 0.065 - scuffs * 0.12, 0.19, 0.64);
        SPECULAR = 0.52;
    }
}
