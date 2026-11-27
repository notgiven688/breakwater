shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform float seed = 0.0;
uniform float brightness = 0.0;

float jag(float y, float salt) {
    float row = floor(y);
    float a = fract(sin(row * 127.1 + salt) * 43758.54);
    float b = fract(sin((row + 1.0) * 127.1 + salt) * 43758.54);
    return mix(a, b, fract(y)) - 0.5;
}

float channel(float y) {
    return 0.51 + jag(y * 6.0, seed) * 0.29 + jag(y * 21.0, seed + 43.0) * 0.09 + y * 0.06;
}

float filament(float distance, float width) {
    float edge = max(fwidth(distance), 0.0006);
    return 1.0 - smoothstep(width, width + edge, distance);
}

void fragment() {
    float y = UV.y;
    float trunk = abs(UV.x - channel(y));
    float reach = smoothstep(0.06, 0.25, y) * (1.0 - smoothstep(0.83, 0.97, y));
    float cable = filament(trunk, 0.0018) * reach;
    float corona = exp(-trunk * 91.0) * reach;
    float right = y - 0.39;
    float left = y - 0.53;
    float branch_right = channel(0.39) + right * 0.76 + jag(right * 24.0, seed + 19.0) * min(0.10, right * 2.1);
    float branch_left = channel(0.53) - left * 0.87 + jag(left * 20.0, seed + 96.0) * min(0.085, left * 1.9);
    float forks = filament(abs(UV.x - branch_right), 0.0008) * step(0.0, right) * (1.0 - smoothstep(0.10, 0.24, right));
    forks += filament(abs(UV.x - branch_left), 0.0008) * step(0.0, left) * (1.0 - smoothstep(0.085, 0.22, left));
    vec2 cloud_offset = (UV - vec2(channel(0.26), 0.25)) * vec2(2.4, 3.9);
    float glow = pow(max(0.0, 1.0 - length(cloud_offset)), 1.8) * smoothstep(0.0, 0.17, y);
    ALBEDO = vec3(0.19, 0.33, 0.66) * (glow + corona * 0.71) +
        vec3(2.9, 4.1, 6.0) * (cable + forks * 0.39);
    ALPHA = brightness;
}
