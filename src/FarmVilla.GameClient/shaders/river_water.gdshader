shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, specular_schlick_ggx;

uniform vec4 shallow_color : source_color = vec4(0.42, 0.84, 0.87, 0.78);
uniform vec4 deep_color : source_color = vec4(0.12, 0.44, 0.62, 0.90);
uniform vec4 foam_color : source_color = vec4(0.92, 0.98, 1.0, 0.88);
uniform float flow_speed = 0.42;
uniform float wave_scale = 5.5;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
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

void vertex() {
	float t = TIME * 1.9;
	float ripple = sin(VERTEX.x * 2.1 + t) * cos(VERTEX.z * 1.7 - t * 0.8) * 0.035;
	VERTEX.y += ripple;
}

void fragment() {
	// UV.x is across river width (0 and 1 at banks, 0.5 at center); UV.y is along flow
	float bank_dist = abs(UV.x - 0.5) * 2.0; // 0 in center, 1 at shore
	float depth_factor = smoothstep(0.96, 0.28, bank_dist);

	vec2 uv_a = vec2(UV.x * 3.0, UV.y * wave_scale - TIME * flow_speed);
	vec2 uv_b = vec2(UV.x * 5.2 + 0.35, UV.y * (wave_scale * 1.4) - TIME * flow_speed * 1.28);
	float n1 = noise2d(uv_a * 4.5);
	float n2 = noise2d(uv_b * 6.0);
	float combined = (n1 + n2) * 0.5;

	// Normal perturbation for flowing water surface
	vec2 eps = vec2(0.04, 0.0);
	float nx = noise2d((uv_a + eps.xy) * 4.5) - n1;
	float nz = noise2d((uv_b + eps.yx) * 6.0) - n2;
	NORMAL_MAP = normalize(vec3(-nx * 1.8, -nz * 1.8, 1.0)) * 0.5 + 0.5;
	NORMAL_MAP_DEPTH = 0.65;

	vec4 base_water = mix(shallow_color, deep_color, depth_factor);
	float shore_foam = smoothstep(0.76, 0.98, bank_dist + (combined - 0.5) * 0.22);
	float crest_foam = smoothstep(0.76, 0.92, combined) * 0.35;
	float foam_mask = clamp(shore_foam * 0.72 + crest_foam, 0.0, 1.0);

	ALBEDO = mix(base_water.rgb, foam_color.rgb, foam_mask);
	ALPHA = mix(base_water.a, foam_color.a, foam_mask * 0.6);
	ROUGHNESS = mix(0.06, 0.25, foam_mask);
	METALLIC = 0.12;
	SPECULAR = 0.68;
}
