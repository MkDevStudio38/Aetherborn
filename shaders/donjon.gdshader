shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;
#define RICH
#else
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;
#endif
// Maçonnerie des donjons. L'éclairage des torches est déjà dans UV2 (x : torches, y : élément) ;
// il ne reste ici que le vacillement des flammes et la torche du héros.
// COLOR.a : 0 mur, 0,5 sol, 1 voûte.

#include "res://shaders/relief.gdshaderinc"
uniform sampler2D stones : filter_linear_mipmap, repeat_enable;
uniform vec3 wall_tint : source_color = vec3(0.5);
uniform vec3 floor_tint : source_color = vec3(0.5);
uniform vec3 moss_tint : source_color = vec3(0.3, 0.4, 0.2);
uniform vec3 torch_color : source_color = vec3(1.0, 0.62, 0.32);
uniform vec3 element_color : source_color = vec3(0.4, 0.7, 1.0);

varying vec2 lit;

void vertex() {
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float beat = sin(TIME * 7.3 + p.x * 0.35) * 0.05 + sin(TIME * 12.7 + p.z * 0.5) * 0.04;
	lit = vec2(UV2.x * (0.95 + beat), UV2.y * (0.85 + 0.15 * sin(TIME * 1.4 + p.x * 0.1 + p.z * 0.1)));
}

void fragment() {
	vec4 t = texture(stones, UV * 0.25);
	bool is_floor = COLOR.a > 0.25 && COLOR.a < 0.75;
	float detail = is_floor ? t.g : (COLOR.a < 0.25 ? t.r : t.b);
	vec3 tint = is_floor ? floor_tint : wall_tint;
	// La mousse s'accroche aux joints, donc aux creux.
	float moss = smoothstep(0.62, 0.9, t.a + (0.5 - detail) * 0.7) * 0.75;
	vec3 c = mix(tint, moss_tint, moss) * clamp(1.0 + (detail - 0.5) * 2.1, 0.0, 2.0);
#ifdef RICH
	// Les teintes des matières sont déjà converties : seul le détail se creuse, avec un vrai relief et des dalles un peu lustrées.
	c *= clamp(0.55 + detail * 0.9, 0.0, 1.3);
	vec3 which = is_floor ? vec3(0.0, 1.0, 0.0) : (COLOR.a < 0.25 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 0.0, 1.0));
	vec2 at = UV * 0.25, e = relief_step(textureSize(stones, 0), at);
	vec2 slope = (vec2(dot(texture(stones, at + vec2(e.x, 0.0)).rgb, which), dot(texture(stones, at + vec2(0.0, e.y)).rgb, which)) - detail) / e;
	NORMAL = relief(NORMAL, VERTEX, at, slope, 0.06);
	ROUGHNESS = is_floor ? mix(0.75, 0.4, detail) : 0.85;
#endif
	ALBEDO = c;
	EMISSION = c * (torch_color * lit.x + element_color * lit.y);
#ifdef RICH
	EMISSION *= 1.5;
#endif
}

void light() {
	DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT) * 0.8 + 0.2, 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI;
}
