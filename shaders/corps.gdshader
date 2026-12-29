shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_disabled, diffuse_burley;
#define RICH
#else
render_mode cull_disabled, diffuse_lambert, ambient_light_disabled;
#endif
// Corps du héros et des gobelins : couleurs prises telles quelles dans la planche, cheveux découpés par A.

#include "res://shaders/relief.gdshaderinc"

uniform sampler2D sheet : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 tint : source_color = vec3(1.0);
uniform float shine = 0.0;                    // métal des armures
uniform float stone = 0.0;                    // 1 : changé en statue
global uniform vec3 ambient_sky;
global uniform vec3 sky_horizon;

varying vec3 ambient;

void vertex() {
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	ambient = ambient_sky * mix(vec3(0.55, 0.50, 0.42), vec3(1.05), n.y * 0.5 + 0.5);
}

void fragment() {
	vec4 t = texture(sheet, UV);
	if (t.a < 0.4) discard;
	if (!FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = t.rgb * tint * COLOR.rgb;       // COLOR : creux assombris du squelette, blanc ailleurs
	ALBEDO = mix(ALBEDO, vec3(0.30, 0.31, 0.34) * (0.55 + 0.9 * dot(ALBEDO, vec3(0.3, 0.6, 0.1))), stone);
#ifdef RICH
	ROUGHNESS = mix(0.62, 0.34, shine);
	METALLIC = shine * 0.7;
	RIM = 0.25; RIM_TINT = 0.6;
	vec2 e = relief_step(textureSize(sheet, 0), UV);
	vec2 slope = (vec2(dot(texture(sheet, UV + vec2(e.x, 0.0)).rgb, vec3(0.33)), dot(texture(sheet, UV + vec2(0.0, e.y)).rgb, vec3(0.33))) - dot(texture(sheet, UV).rgb, vec3(0.33))) / e;
	NORMAL = relief(NORMAL, VERTEX, UV, slope, 0.005);
#else
	EMISSION = ALBEDO * ambient;
	if (shine > 0.0) {
		float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
		EMISSION += sky_horizon * ambient * t.rgb * rim * shine;
	}
#endif
}

#ifndef RICH
void light() {
	float n = dot(NORMAL, LIGHT);
	// La peau et l'étoffe laissent filer un peu de lumière au bord de l'ombre.
	DIFFUSE_LIGHT += clamp(n * 0.85 + 0.15, 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), mix(24.0, 48.0, shine)) * (0.05 + shine) * ATTENUATION * LIGHT_COLOR * step(0.0, n);
}

#endif
