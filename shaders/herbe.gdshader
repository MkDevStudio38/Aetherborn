shader_type spatial;
render_mode cull_disabled, diffuse_burley;
// Brins d'herbe du rendu riche. COLOR : teinte du sol, et hasard de la touffe dans l'alpha. UV.y : hauteur dans le brin.

#include "res://shaders/wind.gdshaderinc"
#include "res://shaders/pre.gdshaderinc"

uniform float reach = 60.0;                    // au-delà, plus aucune touffe

varying vec3 tone;
varying float high;
varying float calm;                            // de 0 près du héros à 1 au loin : la prairie s'unit, sinon elle scintille

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float away = distance(CAMERA_POSITION_WORLD, origin), chance = COLOR.a;
	// Au loin les touffes s'éclaircissent une à une au lieu de disparaître ensemble.
	VERTEX *= 1.0 - smoothstep(0.85, 1.0, away / (reach * mix(0.55, 1.0, chance)));
	VERTEX.xz *= 1.0 + smoothstep(12.0, 50.0, away) * 0.5;
	calm = smoothstep(2.0, 13.0, away);
	// Un brin plus fin qu'un point d'image apparaît et disparaît au moindre mouvement : il garde au moins cette largeur. UV2 : côté du brin.
	float point = away * 2.0 / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y) / max(length(MODEL_MATRIX[1].xyz), 0.01);
	VERTEX.xz += UV2 * max(point * 0.7 - 0.012, 0.0) * step(0.001, dot(VERTEX, VERTEX)) * (1.0 - UV.y * 0.7);
	// Au loin, chaque brin prend la lumière du sol qui le porte.
	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), calm * 0.9));
	float g = gust(origin.xz, TIME), bend = UV.y * UV.y;
	vec3 push = vec3(g * 0.20 + sin(TIME * 2.1 + origin.x * 1.7 + origin.z + UV.x * 6.0) * 0.03, -g * 0.05, cos(TIME * 1.7 + origin.z * 1.3) * 0.025) * bend * (1.0 - calm * 0.6);
	mat3 basis = mat3(MODEL_MATRIX);
	VERTEX += (push * basis) / dot(basis[1], basis[1]);
	high = UV.y;
	float dry = fract(chance * 7.3 + UV.x * 3.1);
	tone = mix(pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2)) * 1.0 * vec3(0.95, 1.0, 0.74) * gilded(origin.xz), vec3(0.26, 0.20, 0.08), smoothstep(0.82, 1.0, dry) * 0.6 * (1.0 - calm * 0.8)) * mix(1.0, mix(0.8, 1.25, fract(chance * 3.7 + UV.x)), 1.0 - calm * 0.85);
}

void fragment() {
	if (!FRONT_FACING) NORMAL = -NORMAL;          // Godot retourne la normale au dos du brin : on la remet vers le ciel
	ALBEDO = tone * mix(mix(0.55, 1.12, high), 0.72, calm * 0.9);
	AO = mix(mix(0.35, 1.0, clamp(high, 0.0, 1.0)), 0.9, calm * 0.9);
	ROUGHNESS = mix(0.75, 1.0, calm);
	SPECULAR = 0.1 * (1.0 - calm);
	BACKLIGHT = tone * vec3(0.55, 0.65, 0.2) * mix(max(high, 0.0), 0.12, calm * 0.9);
}
