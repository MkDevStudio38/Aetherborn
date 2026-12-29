shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;
#define RICH
#else
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled, shadows_disabled;
#endif
// Piliers, urnes, bannières et autres décors fixes d'un donjon : même lumière précalculée que les murs, dans UV2.

#include "res://shaders/relief.gdshaderinc"
uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform vec3 torch_color : source_color = vec3(1.0, 0.62, 0.32);
uniform vec3 element_color : source_color = vec3(0.4, 0.7, 1.0);

varying vec2 lit;

void vertex() {
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float beat = sin(TIME * 7.3 + p.x * 0.35) * 0.05 + sin(TIME * 12.7 + p.z * 0.5) * 0.04;
	lit = vec2(UV2.x * (0.95 + beat), UV2.y * (0.85 + 0.15 * sin(TIME * 1.4 + p.x * 0.1 + p.z * 0.1)));
	// COLOR.a < 1 : tissu qui ondule, d'autant plus qu'il est bas.
	float loose = 1.0 - COLOR.a;
	VERTEX += NORMAL * sin(TIME * 1.7 + p.x + p.z + p.y * 2.2) * 0.16 * loose;
}

void fragment() {
	vec3 c = COLOR.rgb * (0.28 + texture(sheet, UV).rgb * 1.2);
#ifdef RICH
	c = real(c);
	vec2 e = relief_step(textureSize(sheet, 0), UV);
	vec2 slope = (vec2(texture(sheet, UV + vec2(e.x, 0.0)).g, texture(sheet, UV + vec2(0.0, e.y)).g) - texture(sheet, UV).g) / e;
	NORMAL = relief(NORMAL, VERTEX, UV, slope, 0.025);
#endif
	ALBEDO = c;
	EMISSION = c * (torch_color * lit.x + element_color * lit.y);
#ifdef RICH
	EMISSION *= 1.5;
#endif
}

void light() {
	DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT) * 0.75 + 0.25, 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI;
}
