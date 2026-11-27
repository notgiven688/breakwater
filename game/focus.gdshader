shader_type canvas_item;
render_mode unshaded;

uniform float amount = 0.0;
uniform sampler2D scene : hint_screen_texture, filter_linear, repeat_disable;
global uniform float presentation_time;

void fragment() {
    vec2 center = SCREEN_UV - 0.5;
    float rim = smoothstep(0.28, 0.71, length(center));
    vec2 split = center * (0.0025 * rim * amount);
    vec3 natural = texture(scene, SCREEN_UV).rgb;
    vec3 refracted = vec3(texture(scene, SCREEN_UV + split).r, natural.g, texture(scene, SCREEN_UV - split).b);
    float luminance = dot(refracted, vec3(0.2126, 0.7152, 0.0722));
    float warm_light = smoothstep(0.10, 0.38, refracted.r - refracted.b) * smoothstep(0.31, 0.73, refracted.r);
    vec3 cold = mix(refracted, luminance * vec3(0.77, 1.00, 1.14), mix(0.48, 0.13, warm_light));
    vec3 graded = mix(natural, cold * vec3(0.91, 1.03, 1.075), amount);
    float grain = fract(sin(dot(floor(FRAGCOORD.xy) + floor(presentation_time * 24.0) * 0.31, vec2(12.9898, 78.233))) * 43758.54);
    graded *= 1.0 - rim * (0.16 + amount * 0.23);
    graded += (grain - 0.5) * 0.014 * smoothstep(0.02, 0.26, luminance);
    COLOR = vec4(graded, 1.0);
}
