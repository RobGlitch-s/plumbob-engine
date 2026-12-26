float shaftStrength() {
    return 1.12 * ambient.clouds.y * smoothstep(0.10, 0.45, ambient.contact.z)
         * (1.0 - smoothstep(0.25, 0.85, ambient.clouds.x))
         * (1.0 - smoothstep(0.05, 0.50, ambient.weather.x))
         * (1.0 - smoothstep(0.25, 0.82, ambient.weather.w))
         * smoothstep(0.35, 0.85, ambient.view.z);
}

vec2 shadowProjection() {
    vec2 slope = ambient.sunLot.xy / max(ambient.sunLot.z, 0.18);
    return vec2(32.0 * (slope.x - slope.y), 16.0 * (slope.x + slope.y) - 40.0)
         * (ambient.view.z / ambient.extent.w);
}
