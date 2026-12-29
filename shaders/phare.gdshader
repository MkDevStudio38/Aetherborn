shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
// Colonne de lumière au-dessus d'un donjon à découvrir : visible de loin, elle s'efface quand on arrive.

uniform vec3 tint : source_color = vec3(1.0);

varying float away;

void vertex() {
	away = smoothstep(18.0, 60.0, distance(MODEL_MATRIX[3].xz, CAMERA_POSITION_WORLD.xz));
}

void fragment() {
	float core = pow(clamp(dot(normalize(NORMAL), normalize(vec3(VIEW.x, 0.0, VIEW.z))), 0.0, 1.0), 2.5);
	float height = clamp(1.0 - UV.y, 0.0, 1.0); // 0 au pied, 1 en haut ; borné, car le calcul déborde au bord du triangle
	float pulse = 0.85 + 0.15 * sin(TIME * 1.2 + height * 14.0);
	ALBEDO = tint * core * pow(1.0 - height, 1.4) * pulse * away * 1.15;
}
