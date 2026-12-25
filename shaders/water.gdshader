shader_type spatial;
render_mode cull_disabled, specular_disabled, diffuse_lambert, shadows_disabled;

varying vec3 wp;

void vertex() {
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += sin(TIME * 1.1 + wp.x * 0.35) * 0.05 + cos(TIME * 0.9 + wp.z * 0.42) * 0.05;
}

void fragment() {
	float ripple = sin(wp.x * 0.6 + TIME) * sin(wp.z * 0.7 - TIME * 0.8);
	ALBEDO = mix(vec3(0.02, 0.16, 0.24), vec3(0.05, 0.28, 0.36), smoothstep(-0.6, 0.9, ripple));
	ALPHA = 0.78;
}
