shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
// Décor et personnages : couleurs portées par les sommets, balancement au vent facultatif.

uniform float sway = 0.0;
uniform float glow = 0.0;
global uniform vec3 ambient_sky;

varying flat vec3 ambient;

void vertex() {
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	// Lumière du ciel par-dessus, reflet plus chaud et plus sombre du sol par-dessous.
	ambient = ambient_sky * mix(vec3(0.62, 0.58, 0.46), vec3(1.06), n.y * 0.5 + 0.5);
	if (sway > 0.0) {
		vec3 origin = MODEL_MATRIX[3].xyz;
		float bend = sway * VERTEX.y * VERTEX.y * 0.02;
		VERTEX.x += sin(TIME * 1.6 + origin.x * 0.7 + origin.z * 0.4) * bend;
		VERTEX.z += cos(TIME * 1.3 + origin.z * 0.6) * bend * 0.6;
	}
}

void fragment() {
	ALBEDO = COLOR.rgb;
	EMISSION = COLOR.rgb * (ambient + glow);
}
