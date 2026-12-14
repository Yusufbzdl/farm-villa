shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, specular_schlick_ggx;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
uniform bool has_albedo_tex = false;
uniform bool has_normal_tex = false;
uniform vec4 albedo_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float alpha_scissor : hint_range(0.0, 1.0) = 0.45;
uniform float sway_strength = 0.08;
uniform float sway_speed = 1.65;
uniform float roughness_val : hint_range(0.0, 1.0) = 0.85;

void vertex() {
	vec3 world_p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float height_mask = clamp(VERTEX.y * 0.45, 0.0, 1.4);
	float wave = sin(TIME * sway_speed + world_p.x * 0.65 + world_p.z * 0.52);
	float gust = cos(TIME * (sway_speed * 0.63) + world_p.z * 0.9);
	VERTEX.x += (wave * 0.7 + gust * 0.3) * sway_strength * height_mask;
	VERTEX.z += (gust * 0.6 - wave * 0.25) * sway_strength * 0.7 * height_mask;
}

void fragment() {
	vec4 tex_col = has_albedo_tex ? texture(albedo_tex, UV) : vec4(1.0);
	if (has_albedo_tex && tex_col.a < alpha_scissor) {
		discard;
	}
	ALBEDO = tex_col.rgb * albedo_tint.rgb;
	if (has_normal_tex) {
		NORMAL_MAP = texture(normal_tex, UV).xyz;
	}
	ROUGHNESS = roughness_val;
	METALLIC = 0.0;
}
