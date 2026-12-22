shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, specular_schlick_ggx;

uniform vec4 shallow_color : source_color = vec4(0.24, 0.72, 0.78, 0.80);
uniform vec4 deep_color : source_color = vec4(0.06, 0.30, 0.48, 0.94);
uniform vec4 foam_color : source_color = vec4(0.95, 0.99, 1.0, 0.94);
uniform float flow_speed = 0.65;
uniform float wave_scale = 4.2;
uniform float streak_strength = 0.52;
uniform float waterfall_mode = 0.0; // 0 = river/pond, 1 = cascading waterfall

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float noise2d(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float fbm(vec2 p) {
	float v = 0.0;
	float amp = 0.5;
	for (int i = 0; i < 3; i++) {
		v += noise2d(p) * amp;
		p = p * 2.03 + vec2(13.7, 7.3);
		amp *= 0.5;
	}
	return v;
}

void vertex() {
	float t = TIME * (2.0 + waterfall_mode * 3.5);
	float amp = mix(0.032, 0.055, waterfall_mode);
	float ripple = sin(VERTEX.x * 2.2 + t * 0.7) * cos(VERTEX.z * 1.8 - t) * amp;
	VERTEX.y += ripple;
}

void fragment() {
	// UV.x: 0 and 1 at riverbanks, 0.5 at channel center
	// UV.y: increases strictly downstream (mountain -> valley outflow)
	float bank_dist = abs(UV.x - 0.5) * 2.0;
	float depth_factor = smoothstep(0.98, 0.22, bank_dist);

	// Dual-layer flowing water coordinates (negative TIME scrolls pattern toward +UV.y = downstream)
	float speed = flow_speed * mix(1.0, 2.35, waterfall_mode);
	vec2 uv_a = vec2(UV.x * 4.2, UV.y * wave_scale - TIME * speed);
	vec2 uv_b = vec2(UV.x * 7.5 + 1.3, UV.y * (wave_scale * 1.45) - TIME * speed * 1.34);
	float n1 = fbm(uv_a * 2.4);
	float n2 = fbm(uv_b * 2.8);
	float combined = (n1 + n2) * 0.5;

	// Elongated directional current streaks so flow direction is unmistakable
	vec2 streak_uv = vec2(UV.x * mix(14.0, 18.0, waterfall_mode), UV.y * mix(1.8, 1.35, waterfall_mode) - TIME * speed * 1.65);
	vec2 streak_uv2 = vec2(UV.x * 10.5 + 0.41, UV.y * 1.4 - TIME * speed * 1.18);
	float s1 = smoothstep(0.62, 0.88, noise2d(streak_uv));
	float s2 = smoothstep(0.66, 0.90, noise2d(streak_uv2));
	float current_streaks = clamp(s1 * 0.65 + s2 * 0.55, 0.0, 1.0) * streak_strength;

	// Simulated moving underwater caustics in shallow/mid water
	vec2 c_uv = vec2(UV.x * 6.5, UV.y * wave_scale * 1.8 - TIME * speed * 0.85);
	float caustic = pow(noise2d(c_uv) * noise2d(c_uv.yx * 1.25 + vec2(0.0, -TIME * speed * 0.55)), 1.35) * 1.45;
	vec3 caustic_tint = vec3(0.45, 0.88, 0.95) * caustic * (1.0 - depth_factor * 0.45) * (1.0 - waterfall_mode * 0.6);

	// Procedural flowing normal map for sunlight sparkle and directional ripples
	vec2 eps = vec2(0.05, 0.0);
	float nx = fbm((uv_a + eps.xy) * 2.4) - n1;
	float nz = fbm((uv_b + eps.yx) * 2.8) - n2;
	NORMAL_MAP = normalize(vec3(-nx * 2.4, -nz * 2.4, 1.0)) * 0.5 + 0.5;
	NORMAL_MAP_DEPTH = mix(0.75, 1.0, waterfall_mode);

	// Shore foam + crest foam + directional streaks + extra whitewater on waterfalls
	vec4 base_water = mix(shallow_color, deep_color, depth_factor);
	float shore_foam = smoothstep(0.74, 0.97, bank_dist + (combined - 0.5) * 0.28) * (1.0 - waterfall_mode * 0.3);
	float crest_foam = smoothstep(0.68, 0.86, combined) * mix(0.40, 0.82, waterfall_mode);
	float foam_mask = clamp(shore_foam * 0.80 + crest_foam + current_streaks * mix(0.85, 1.35, waterfall_mode), 0.0, 1.0);

	// Subtle Fresnel edge reflection for realistic grazing-angle view (first-person fishing!)
	float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.6);
	vec3 sky_refl = vec3(0.78, 0.91, 1.0);
	vec3 water_rgb = mix(base_water.rgb + caustic_tint, sky_refl, fresnel * 0.38);

	ALBEDO = mix(water_rgb, foam_color.rgb, foam_mask);
	ALPHA = clamp(mix(base_water.a, foam_color.a, foam_mask * 0.75) + fresnel * 0.10, 0.0, 0.98);
	ROUGHNESS = mix(0.04, 0.34, foam_mask);
	METALLIC = mix(0.14, 0.02, foam_mask);
	SPECULAR = 0.78;
}
