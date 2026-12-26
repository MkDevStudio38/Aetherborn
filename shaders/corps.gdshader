shader_type spatial;
render_mode cull_disabled, diffuse_lambert, ambient_light_disabled;
// Corps du héros et des gobelins : couleurs prises telles quelles dans la planche, cheveux découpés par A.

uniform sampler2D sheet : source_color, filter_linear_mipmap, repeat_disable;
global uniform vec3 ambient_sky;

varying vec3 ambient;

void vertex() {
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	ambient = ambient_sky * mix(vec3(0.55, 0.50, 0.42), vec3(1.05), n.y * 0.5 + 0.5);
}

void fragment() {
	vec4 t = texture(sheet, UV);
	if (t.a < 0.4) discard;
	if (!FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = t.rgb;
	EMISSION = t.rgb * ambient;
}

void light() {
	float n = dot(NORMAL, LIGHT);
	// La peau et l'étoffe laissent filer un peu de lumière au bord de l'ombre.
	DIFFUSE_LIGHT += clamp(n * 0.85 + 0.15, 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), 24.0) * 0.05 * ATTENUATION * LIGHT_COLOR * step(0.0, n);
}
