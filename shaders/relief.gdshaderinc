// Relief tiré de la clarté d'une texture, sans texture supplémentaire.
vec3 relief(vec3 n, vec3 v, float h, float depth) {
	vec3 vx = dFdx(v), vy = dFdy(v), r1 = cross(vy, n), r2 = cross(n, vx);
	float det = dot(vx, r1);
	vec3 slope = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2) * depth;
	slope *= min(1.0, abs(det) * 1.2 / max(length(slope), 1e-12));
	vec3 r = abs(det) * n - slope;
	float size = length(r);
	// Une surface vue par la tranche n'a pas de pente mesurable : la normale reste la sienne.
	return size > 1e-12 ? r / size : n;
}

// Les teintes des sommets sont écrites pour l'écran ; le rendu riche calcule en lumière réelle.
vec3 real(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }
