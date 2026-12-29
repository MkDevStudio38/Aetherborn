// Teinte de la prairie en un point du monde, la même pour les brins et pour le sol qui les porte : sinon le sol apparaît entre eux.
// c : la teinte du climat, en lumière réelle. Elle perd de sa vivacité, et les plaques sèches tirent vers la paille sans s'éclaircir :
// plus claires que le reste, elles viraient au jaune citron en plein soleil.
vec3 pasture(vec3 c, vec2 p) {
	float a = sin(p.x * 0.13 + 1.9 * sin(p.y * 0.071)) + sin(p.y * 0.17 + 1.6 * sin(p.x * 0.093)) + 0.6 * sin(p.x * 0.41 + p.y * 0.33 + 1.2 * sin(p.y * 0.29));
	float light = dot(c, vec3(0.25, 0.65, 0.10));
	c = mix(c, vec3(light) * vec3(0.96, 1.02, 0.66), 0.18);
	c = mix(c, light * vec3(1.14, 0.95, 0.50), smoothstep(0.3, 2.4, a) * 0.5);
	// Une prairie déjà claire est ramenée vers la clarté des autres.
	return c * 0.82 / (1.0 + max(light - 0.10, 0.0) * 2.2);
}
