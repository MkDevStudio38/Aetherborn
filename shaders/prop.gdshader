shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
// Décor et personnages : couleurs portées par les sommets, balancement au vent facultatif.

uniform float sway = 0.0;
uniform float glow = 0.0;

void vertex() {
	if (sway > 0.0) {
		vec3 origin = MODEL_MATRIX[3].xyz;
		float bend = sway * VERTEX.y * VERTEX.y * 0.02;
		VERTEX.x += sin(TIME * 1.6 + origin.x * 0.7 + origin.z * 0.4) * bend;
		VERTEX.z += cos(TIME * 1.3 + origin.z * 0.6) * bend * 0.6;
	}
}

void fragment() {
	ALBEDO = COLOR.rgb;
	EMISSION = COLOR.rgb * glow;
}
