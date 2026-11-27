shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec4 tint : source_color = vec4(1.0, 0.63, 0.31, 1.0);
uniform float progress = 0.0;

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float radius = length(p);
    float angle = atan(p.y, p.x);
    float width = mix(0.105, 0.031, progress);
    float distance_to_front = (radius - 0.85 + sin(angle * 7.0) * 0.009) / width;
    float crest = exp(-distance_to_front * distance_to_front * 3.5);
    float wake = 1.0 - smoothstep(0.04, 0.22, abs(radius - 0.73));
    float breakup = 0.74 + 0.16 * cos(angle * 5.0 + progress * 2.0) + 0.10 * sin(angle * 17.0);
    ALBEDO = tint.rgb * (0.48 + crest * 0.86);
    ALPHA = (crest * 0.46 + wake * 0.18) * breakup * (1.0 - progress) * (1.0 - smoothstep(0.94, 1.0, radius));
}
