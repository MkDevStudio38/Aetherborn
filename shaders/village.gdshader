shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back, diffuse_burley;
#define RICH
#else
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
#endif
// Bâtiments et mobilier des villages. La teinte vient des sommets, la matière de la planche village.png.
// COLOR.a : part de lumière du ciel (0 au fond d'un appentis). UV2.x : matière. UV2.y : lueur, négative si elle ne s'allume que la nuit,
// sous -10 si c'est au contraire le jour qui entre par une vitre.

#include "res://shaders/wind.gdshaderinc"
#include "res://shaders/relief.gdshaderinc"

uniform sampler2DArray sheet : filter_linear_mipmap, repeat_enable;
uniform float night = 0.0;
global uniform vec3 ambient_sky;
global uniform vec3 sky_horizon;

varying flat float layer;
varying vec3 glow;
varying vec3 ambient;
varying float sun;

void vertex() {
	layer = UV2.x;
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float beat = 0.93 + 0.05 * sin(TIME * 7.3 + p.x * 0.6) + 0.04 * sin(TIME * 12.7 + p.z * 0.8);
	glow = UV2.y < -9.0 ? vec3(0.80, 0.93, 1.0) * (-UV2.y - 10.0) * (1.0 - night) : vec3(1.0, 0.56, 0.22) * (UV2.y < 0.0 ? -UV2.y * night : UV2.y) * beat;
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	ambient = ambient_sky * mix(vec3(0.60, 0.56, 0.46), vec3(1.05), n.y * 0.5 + 0.5) * COLOR.a;
	// La toile et les creux laissent moins passer le soleil.
	sun = sunlit(p.xz, TIME) * smoothstep(0.0, 0.7, COLOR.a);
}

void fragment() {
	vec3 t = texture(sheet, vec3(UV, layer)).rgb;
	vec3 tint = COLOR.rgb;
	if (layer > 5.5 && layer < 6.5) {
		// Toile de marché : une bande teinte, une bande écrue.
		tint = mix(tint, vec3(0.80, 0.74, 0.62), smoothstep(0.35, 0.65, t.b));
		t.b = t.g;
	}
	vec3 c = tint * clamp(0.12 + t * 1.76, 0.0, 2.0);
	ALBEDO = c;
#ifdef RICH
	ALBEDO = real(c);
	EMISSION = glow * (0.55 + t) * 1.6;
	AO = clamp(COLOR.a, 0.0, 1.0);
	ROUGHNESS = 0.85;
	NORMAL = relief(NORMAL, VERTEX, dot(t, vec3(0.33)), 0.05);
#else
	EMISSION = c * ambient + glow * (0.55 + t);
#endif
}

#ifndef RICH
void light() {
	float n = clamp(dot(NORMAL, LIGHT) * 0.85 + 0.15, 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) n *= sun;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
}

#endif
