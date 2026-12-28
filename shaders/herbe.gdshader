shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// Brins d'herbe du rendu riche. COLOR : teinte du sol, et hasard de la touffe dans l'alpha. UV.y : hauteur dans le brin.

#include "res://shaders/wind.gdshaderinc"

uniform float reach = 60.0;                    // au-delà, plus aucune touffe

varying vec3 tone;
varying float high;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float away = distance(CAMERA_POSITION_WORLD, origin), chance = COLOR.a;
	// Au loin les touffes s'éclaircissent une à une au lieu de disparaître ensemble.
	VERTEX *= 1.0 - smoothstep(0.85, 1.0, away / (reach * mix(0.55, 1.0, chance)));
	VERTEX.xz *= 1.0 + smoothstep(12.0, 50.0, away) * 0.8;
	float g = gust(origin.xz, TIME), bend = UV.y * UV.y;
	vec3 push = vec3(g * 0.20 + sin(TIME * 2.1 + origin.x * 1.7 + origin.z + UV.x * 6.0) * 0.03, -g * 0.05, cos(TIME * 1.7 + origin.z * 1.3) * 0.025) * bend;
	mat3 basis = mat3(MODEL_MATRIX);
	VERTEX += (push * basis) / dot(basis[1], basis[1]);
	high = UV.y;
	float dry = fract(chance * 7.3 + UV.x * 3.1);
	tone = mix(pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2)) * 1.0 * vec3(0.90, 1.0, 0.72), vec3(0.22, 0.17, 0.05), smoothstep(0.82, 1.0, dry) * 0.6) * mix(0.8, 1.25, fract(chance * 3.7 + UV.x));
}

void fragment() {
	if (!FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = tone * mix(0.55, 1.25, high);
	AO = mix(0.35, 1.0, clamp(high, 0.0, 1.0));
	ROUGHNESS = 0.75;
	SPECULAR = 0.1;
	BACKLIGHT = tone * vec3(0.55, 0.65, 0.2) * max(high, 0.0);
}
