shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;

uniform vec3 lit : source_color;
uniform vec3 shade : source_color;
uniform vec3 horizon : source_color;
uniform vec3 sun_dir;

varying vec3 tone;

void vertex() {
	VERTEX.y = max(VERTEX.y, -1.5);          // base plate
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	float light = clamp(n.y * 0.55 + dot(n, sun_dir) * 0.35 + 0.45, 0.0, 1.0);
	vec3 centre = MODEL_MATRIX[3].xyz - CAMERA_POSITION_WORLD;
	// Au loin, le nuage se fond dans l'horizon.
	tone = mix(mix(shade, lit, light), horizon, smoothstep(280.0, 430.0, length(centre.xz)));
}

void fragment() {
	ALBEDO = tone;
}
