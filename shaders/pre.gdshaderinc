// Plaques dorées de la prairie : la même teinte pour les brins et pour le sol qui les porte, sinon le sol apparaît entre eux.
vec3 gilded(vec2 p) {
	float a = sin(p.x * 0.13 + 1.9 * sin(p.y * 0.071)) + sin(p.y * 0.17 + 1.6 * sin(p.x * 0.093)) + 0.6 * sin(p.x * 0.41 + p.y * 0.33 + 1.2 * sin(p.y * 0.29));
	return mix(vec3(0.92, 0.95, 0.90), vec3(1.42, 1.08, 0.72), smoothstep(0.1, 2.2, a));
}
