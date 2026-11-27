vec3 storm_sky(sampler2D plate, vec3 direction) {
    float height = direction.y;
    float haze = exp(-abs(height + 0.055) * 6.3);
    vec3 flood = mix(vec3(0.013, 0.024, 0.032), vec3(0.024, 0.020, 0.017),
        smoothstep(-0.35, 0.65, direction.x));
    // Sample the cloud-only part of the artwork outside the forward harbor projection.
    vec2 sheet = vec2(direction.x * 0.88 - direction.z * 0.48, direction.x * 0.48 + direction.z * 0.88);
    float rise = smoothstep(-0.03, 0.85, height);
    // Use equal texel scale on both axes of the 2:1 artwork to avoid stretching the clouds.
    vec2 clouds_uv = vec2(0.41, 0.184) + sheet * vec2(0.089, 0.178) / (1.0 + max(height, 0.0));
    vec3 clouds = texture(plate, clouds_uv).rgb * vec3(0.70, 0.79, 0.91);
    clouds *= smoothstep(-0.19, 0.105, height);
    return vec3(0.003, 0.005, 0.009) + flood * haze + clouds * mix(0.36, 0.76, rise);
}

vec3 harbor_matte(sampler2D plate, vec3 direction, vec3 sky) {
    float bearing = atan(direction.x, -direction.z);
    vec2 uv = vec2(0.5 + bearing / 2.42, 0.81 - (direction.y + 0.037) * 1.60);
    float sides = smoothstep(0.33, 0.49, abs(uv.x - 0.5));
    float top = 1.0 - smoothstep(0.0, 0.15, uv.y);
    float bottom = smoothstep(0.95, 1.04, uv.y);
    vec3 painted = texture(plate, clamp(uv, 0.001, 0.999)).rgb * vec3(1.39, 1.49, 1.56);
    return mix(painted, sky, max(sides, max(top, bottom)));
}
