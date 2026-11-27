shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;

#include "res://harbor_projection.gdshaderinc"
#include "res://surface_detail.gdshaderinc"
uniform sampler2D harbor : source_color, filter_linear_mipmap, repeat_disable;
uniform float weather_time;
uniform float waterline;
varying vec3 water_point;

void vertex() {
    vec2 p = VERTEX.xz;
    VERTEX.y += 0.024 * sin(p.y * 1.15 + p.x * 0.87 + weather_time * 1.74);
    VERTEX.y += 0.014 * sin(p.y * 2.72 - p.x * 0.92 - weather_time * 1.47);
    water_point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec2 p = water_point.xz;
    vec3 ray = normalize(water_point - CAMERA_POSITION_WORLD);
    float range = distance(CAMERA_POSITION_WORLD.xz, p);
    float wave_phase = sin(p.x * 0.21 + sin(p.y * 0.13) * 1.5) + sin(p.y * 0.26 - p.x * 0.14);
    float chop = sin(p.y * 4.7 + sin(p.x * 1.3) * 1.4 + wave_phase * 1.9 + weather_time * 2.9);
    float swell = sin(p.y * 1.7 - p.x * 0.77 + wave_phase * 0.74 + weather_time * 1.3);
    float stripe = pow(max(0.0, chop * 0.64 + swell * 0.36), 3.0);
    stripe *= mix(1.0, 0.27, smoothstep(55.0, 159.0, range)) * mix(1.0, 0.54, smoothstep(0.16, 0.66, -ray.y));
    float shimmer = sin(p.y * 15.0 + p.x * 4.87 + weather_time * 5.8) * 0.12 + 0.88;
    vec3 mirrored = vec3(ray.x, -ray.y * 0.56 + chop * 0.032, ray.z);
    vec3 sky = harbor_matte(harbor, normalize(mirrored), vec3(0.009, 0.015, 0.023));
    float column = exp(-abs(p.x - (chop + swell) * 1.1 - 8.3) * 0.19);
    float berth = exp(-abs(p.y + 24.5) * 0.075);
    vec3 near_water = vec3(0.004, 0.009, 0.014) + sky * (0.21 + stripe * 0.94) * shimmer;
    near_water += vec3(0.16, 0.082, 0.028) * column * berth * stripe * 0.37;

    // Haze the local water before blending into the projected harbor horizon.
    float shore = exp(-abs(p.y - waterline) * 0.031);
    vec2 drift = p * vec2(0.082, 0.15) - weather_time * vec2(0.031, 0.022);
    float mist = smoothstep(5.0, 29.0, range) * (1.0 - smoothstep(0.08, 0.42, -ray.y));
    mist *= shore * mix(0.30, 0.59, surface_noise(drift));
    near_water = mix(near_water, vec3(0.030, 0.044, 0.058), mist);

    vec3 painted = harbor_matte(harbor, ray, storm_sky(harbor, ray));
    float near_horizon = smoothstep(-0.157, -0.072, ray.y);
    float far_water = max(smoothstep(17.0, 73.0, range) * near_horizon, smoothstep(138.0, 312.0, range));
    ALBEDO = mix(near_water, painted, far_water);
}
