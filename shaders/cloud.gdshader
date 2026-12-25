shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled, cull_back;
// Tout se passe ici : dérive, bouclage autour du joueur et bords vaporeux, sans rien renvoyer à la carte chaque image.

uniform vec3 lit : source_color;
uniform vec3 shade : source_color;
uniform vec3 horizon : source_color;
uniform vec3 sun_dir;
uniform vec3 viewer;
uniform float drift;

const float RANGE = 520.0;

varying vec3 tone;
varying float soft;

void vertex() {
	VERTEX.y = max(VERTEX.y, -1.5);          // base plate
	vec3 centre = MODEL_MATRIX[3].xyz;
	vec2 at = mod(centre.xz + vec2(drift, 0.0) - viewer.xz, RANGE * 2.0) - RANGE;
	// Toujours de profil pour le joueur : le nuage garde une belle silhouette allongée.
	vec2 away = normalize(at + vec2(0.01, 0.0));
	mat3 turn = mat3(vec3(-away.y, 0.0, away.x), vec3(0.0, 1.0, 0.0), vec3(-away.x, 0.0, -away.y));
	vec3 n = turn * NORMAL;
	vec3 world = turn * (VERTEX * vec3(length(MODEL_MATRIX[0]), length(MODEL_MATRIX[1]), length(MODEL_MATRIX[2]))) + vec3(viewer.x + at.x, centre.y, viewer.z + at.y);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(world, 1.0)).xyz;
	float light = clamp(n.y * 0.5 + dot(n, sun_dir) * 0.4 + 0.45, 0.0, 1.0);
	float far = smoothstep(330.0, 510.0, length(at));
	tone = mix(mix(shade, lit, light), horizon, far);
	soft = 1.0 - far * far;
}

void fragment() {
	float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	ALBEDO = tone;
	ALPHA = smoothstep(0.05, 0.62, facing) * 0.94 * soft;
}
