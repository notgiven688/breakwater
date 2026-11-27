shader_type spatial;
render_mode blend_mix, depth_prepass_alpha, cull_disabled;

#include "res://surface_detail.gdshaderinc"

void fragment() {
    float grazing = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 3.1);
    vec2 grid = UV * 14.0;
    vec2 edges = abs(fract(grid) - 0.5);
    vec2 footprint = max(fwidth(grid), vec2(0.005));
    vec2 mesh = 1.0 - smoothstep(vec2(0.017), vec2(0.017) + footprint, edges);
    float wire = max(mesh.x, mesh.y) * surface_detail(grid);
    float condensation = surface_noise(UV * vec2(18.0, 3.6) + vec2(1.6, 6.1));
    float streak = smoothstep(0.65, 0.91, condensation) * surface_detail(UV * 18.0);
    ALBEDO = mix(vec3(0.081, 0.16, 0.177), vec3(0.27, 0.31, 0.29), wire * 0.42 + streak * 0.12);
    EMISSION = vec3(0.019, 0.049, 0.060) * (0.24 + grazing);
    METALLIC = 0.08;
    SPECULAR = 0.77;
    ROUGHNESS = 0.12 + wire * 0.20 + streak * 0.26;
    CLEARCOAT = 0.56 * (1.0 - streak * 0.45);
    CLEARCOAT_ROUGHNESS = 0.095 + streak * 0.19;
    ALPHA = 0.14 + grazing * 0.49 + wire * 0.12 + streak * 0.08;
}
