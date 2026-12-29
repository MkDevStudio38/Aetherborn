shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back;
#define RICH
#else
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
#endif
// Cristaux : opaques, donc légers à afficher. La profondeur est feinte par des veines qui glissent avec le regard.
// COLOR.a = 1 pour la roche où ils poussent, 0 pour le cristal.

#include "res://shaders/relief.gdshaderinc"
uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform float glow = 0.55;
global uniform vec3 ambient_sky;

varying vec3 ambient;
varying float gem;
varying vec3 eye;                               // direction du regard dans le repère de la facette

void vertex() {
	gem = 1.0 - COLOR.a;
	mat3 m = mat3(MODEL_MATRIX);
	vec3 n = normalize(m * NORMAL), w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	ambient = ambient_sky * mix(vec3(0.62, 0.58, 0.46), vec3(1.06), n.y * 0.5 + 0.5);
	vec3 v = normalize(CAMERA_POSITION_WORLD - w), side = normalize(cross(vec3(0.01, 1.0, 0.02), n) + vec3(0.0001));
	eye = vec3(dot(v, side), dot(v, cross(n, side)), dot(v, n));
}

/// Case « roche » de la planche, répétée en miroir.
vec3 rock(vec2 q) {
	q = 1.0 - abs(mod(q, 2.0) - 1.0);
	return texture(sheet, (vec2(3.0, 0.0) + 0.03 + 0.94 * q) / 4.0).rgb;
}

void fragment() {
	if (gem < 0.5) {
		ALBEDO = COLOR.rgb * (0.28 + texture(sheet, UV).rgb * 1.2);
#ifdef RICH
		ALBEDO = real(ALBEDO);
		ROUGHNESS = 0.85;
#else
		EMISSION = ALBEDO * ambient;
#endif
	} else {
		vec2 q = (fract(UV * 4.0) - 0.03) / 0.94;       // place dans la facette
		vec3 v = normalize(eye);
		float facing = clamp(v.z, 0.0, 1.0), fres = pow(1.0 - facing, 3.0);
		vec2 slip = v.xy / (0.45 + facing);
		// Deux couches de veines, l'une plus enfoncée que l'autre.
		float near = rock(q * vec2(0.35, 0.8) - slip * 0.10).g, deep = rock(q * vec2(0.5, 0.45) + 0.37 - slip * 0.30).r;
		float vein = smoothstep(0.58, 0.95, near) * 0.55 + smoothstep(0.50, 0.95, deep) * 0.8;
		float edge = smoothstep(0.86, 0.99, abs(q.x * 2.0 - 1.0));
		float frost = smoothstep(0.35, 0.75, near) * 0.18;
		vec3 c = COLOR.rgb * (0.42 + frost + vein * 0.9) + COLOR.rgb * edge * 0.5;
		// Le ciel, ou la torche, se reflète sur les faces vues de biais.
#ifdef RICH
		ALBEDO = real(c);
		ROUGHNESS = 0.12;
		EMISSION = real(COLOR.rgb) * glow * (0.35 + vein * 1.8 + edge * 0.5 + fres * 0.6);
#else
		ALBEDO = c;
		EMISSION = c * ambient + COLOR.rgb * glow * (0.22 + vein * 1.1 + edge * 0.35 + fres * 0.5) + ambient * fres * 0.6;
#endif
	}
}

#ifndef RICH
void light() {
	float n = clamp(dot(NORMAL, LIGHT) * 0.75 + 0.25, 0.0, 1.0);
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
	if (gem > 0.5) SPECULAR_LIGHT += pow(max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), 60.0) * 1.6 * ATTENUATION * LIGHT_COLOR / PI;
}

#endif
