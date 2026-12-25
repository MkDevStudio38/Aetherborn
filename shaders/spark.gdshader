shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, fog_disabled;
// Étincelle : un point lumineux face à la caméra.

varying float near;

void vertex() {
	vec3 centre = MODEL_MATRIX[3].xyz;
	float size = length(MODEL_MATRIX[0].xyz);
	// Tout près de l'œil, une étincelle deviendrait un gros disque : elle s'efface.
	near = smoothstep(0.8, 2.2, -(VIEW_MATRIX * vec4(centre, 1.0)).z);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(centre, 1.0) + vec4(VERTEX.xy * size, 0.0, 0.0));
}

void fragment() {
	float d = length(UV - 0.5) * 2.0;
	ALBEDO = COLOR.rgb;
	ALPHA = COLOR.a * near * smoothstep(1.0, 0.3, d);
}
