shader_type sky;

void sky() {
    vec3 direction = EYEDIR;
    float overhead = max(0.0, direction.y);
    float key = pow(max(0.0, dot(direction, normalize(vec3(-0.57, 0.72, 0.39)))), 7.0);
    float rim = pow(max(0.0, dot(direction, normalize(vec3(0.76, 0.42, -0.48)))), 19.0);
    float strip = pow(max(0.0, dot(direction, normalize(vec3(-0.70, 0.27, -0.66)))), 4.0)
        * exp(-abs(direction.y - 0.31) * 16.0);
    COLOR = vec3(0.10, 0.13, 0.17) + overhead * vec3(0.12, 0.17, 0.25)
        + key * vec3(2.9, 2.32, 1.67) + rim * vec3(1.42, 2.36, 3.3) + strip * vec3(1.25, 1.65, 2.1);
}
