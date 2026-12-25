shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;
// Bouffée de fumée ou de poussière, aux bords doux.

void vertex() {
	vec3 centre = MODEL_MATRIX[3].xyz;
	float size = length(MODEL_MATRIX[0].xyz);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(centre, 1.0) + vec4(VERTEX.xy * size, 0.0, 0.0));
}

void fragment() {
	float d = length(UV - 0.5) * 2.0;
	ALBEDO = COLOR.rgb;
	ALPHA = COLOR.a * smoothstep(1.0, 0.0, d);
}
