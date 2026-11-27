shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;

void fragment() {
    float distance_fade = smoothstep(0.75, 3.4, length(VERTEX));
    ALBEDO = vec3(0.47, 0.64, 0.78);
    ALPHA = distance_fade * 0.24;
}
