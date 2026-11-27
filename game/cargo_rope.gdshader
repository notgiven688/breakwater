shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://surface_detail.gdshaderinc"

void fragment() {
    vec2 wrap = vec2(UV.x, fract(UV.y * 2.0));
    float lay = wrap.x * 6.0 + UV.y * 14.0;
    float twist = cos(lay * TAU);
    float relief = 1.0 - smoothstep(0.2, 0.65, fwidth(lay));
    float fibers = surface_noise(wrap * vec2(84.0, 55.0));
    float dirt = surface_noise(wrap * vec2(10.0, 5.0));
    ALBEDO = vec3(0.043, 0.042, 0.038) * (0.76 + dirt * 0.20 + (fibers - 0.5) * 0.20 + twist * 0.11 * relief);
    ROUGHNESS = 0.68 + dirt * 0.17;
    SPECULAR = 0.34;
}
