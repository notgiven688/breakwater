shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never;

uniform float age;

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    p.x *= 0.86;
    float angle = atan(p.y, p.x + 0.00001);
    float radius = length(p);
    float lobe = 0.39 + cos(angle * 7.0 + age * 1.7) * 0.067 + sin(angle * 13.0 - age * 2.0) * 0.051;
    float tongue = pow(max(0.0, cos(angle * 4.0 + 0.38 + sin(angle * 3.0) * 0.35)), 13.0);
    lobe += tongue * 0.45;
    float jet = 1.0 - smoothstep(lobe * 0.43, lobe, radius);
    float core = 1.0 - smoothstep(0.08, 0.34, radius);
    float fringe = 1.0 - smoothstep(0.32, 0.83, radius);
    float heat = max(core, jet * 0.77);
    ALBEDO = mix(vec3(1.0, 0.23, 0.031), vec3(1.75, 1.42, 0.97), heat);
    ALPHA = max(jet, fringe * 0.23) * (1.0 - smoothstep(0.04, 1.0, age));
}
