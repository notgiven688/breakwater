shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec4 tint : source_color = vec4(1.0, 0.75, 0.44, 1.0);

void fragment() {
    float distance_from_lamp = UV.y;
    float width = mix(0.15, 0.49, distance_from_lamp);
    float beam = 1.0 - smoothstep(width * 0.22, width, abs(UV.x - 0.5));
    ALBEDO = tint.rgb;
    ALPHA = beam * pow(1.0 - distance_from_lamp, 2.5) * 0.16;
}
