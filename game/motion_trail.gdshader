shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

void fragment() {
    float gren = step(1.0, UV.x);
    float intensity = UV.x - gren;
    float across = abs(UV.y * 2.0 - 1.0);
    float core = exp(-across * across * 53.0);
    float halo = exp(-across * across * 7.4);
    float fringe = (across - 0.40) * 16.0;
    float ripple = exp(-fringe * fringe);
    float shoulder = 0.72 + 0.28 * cos(intensity * 24.0);
    vec3 ice = mix(vec3(0.095, 0.54, 0.63), vec3(0.83, 1.58, 1.7), core);
    vec3 brass = mix(vec3(0.85, 0.21, 0.044), vec3(2.28, 1.29, 0.52), core);
    ALBEDO = mix(ice, brass, gren);
    ALPHA = intensity * (core * 0.39 + halo * 0.17 + ripple * shoulder * 0.13) *
        (1.0 - smoothstep(0.75, 1.0, across));
}
