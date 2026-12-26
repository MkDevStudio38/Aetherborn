// Vent et ombres de nuages, communs au terrain et au décor : tout bouge ensemble, sans calcul du processeur.

/// Rafale en un point du monde, de 0 (calme) à 1.
float gust(vec2 p, float t) {
	float w = sin(dot(p, vec2(0.075, 0.032)) - t * 1.15) + 0.6 * sin(dot(p, vec2(-0.045, 0.11)) - t * 0.83);
	return smoothstep(-0.4, 1.5, w);
}

/// Part du soleil qui passe entre les nuages, de 0,5 à 1.
float sunlit(vec2 p, float t) {
	p -= vec2(t * 1.6, 0.0);                    // même vitesse que les nuages
	float c = sin(p.x * 0.021 + 1.7 * sin(p.y * 0.011)) + sin(p.y * 0.026 + 1.3 * sin(p.x * 0.015)) + 0.35 * sin(p.x * 0.07 + p.y * 0.06);
	return 1.0 - 0.5 * smoothstep(0.75, 1.5, c);
}
