// Relief tiré de la clarté d'une texture, sans texture supplémentaire.
// slope : la pente de la hauteur selon U et V. On la mesure en relisant la texture à côté (relief_step) et non avec dFdx de la hauteur :
// dFdx ne change que tous les deux points d'image, et couvrait le bois et la pierre de petits pavés noirs dès qu'on s'en approchait.
vec3 relief(vec3 n, vec3 v, vec2 uv, vec2 slope, float depth) {
	vec3 vx = dFdx(v), vy = dFdy(v), r1 = cross(vy, n), r2 = cross(n, vx);
	float det = dot(vx, r1);
	vec3 lean = sign(det) * (dot(slope, dFdx(uv)) * r1 + dot(slope, dFdy(uv)) * r2) * depth;
	// Pente bornée, en douceur : aucune face ne se retourne contre la lumière.
	float room = abs(det) * 0.9;
	lean *= room / (room + length(lean) + 1e-12);
	vec3 r = abs(det) * n - lean;
	float size = length(r);
	// Une surface vue par la tranche n'a pas de pente mesurable : la normale reste la sienne.
	return size > 1e-12 ? r / size : n;
}

// Relief d'une texture de pentes (R, V = normale) : le repère de la texture se retrouve par les dérivées des coordonnées, lisses sur toute la face.
vec3 carved(vec3 n, vec3 v, vec2 uv, vec2 lean, float force) {
	vec3 r1 = cross(dFdy(v), n), r2 = cross(n, dFdx(v));
	vec2 ux = dFdx(uv), uy = dFdy(uv);
	float way = sign(dot(dFdx(v), r1));
	vec3 t = (r1 * ux.x + r2 * uy.x) * way, b = (r1 * ux.y + r2 * uy.y) * way;
	float size = max(dot(t, t), dot(b, b));
	if (size < 1e-20) return n;
	lean = (lean * 2.0 - 1.0) * force;
	return normalize(n * sqrt(max(1.0 - dot(lean, lean), 0.1)) + (t * lean.x + b * lean.y) / sqrt(size));
}

// Écart entre deux lectures, pour une texture de « size » points : un texel et demi de près, un point d'image de loin.
vec2 relief_step(ivec2 size, vec2 uv) { return max(vec2(1.5) / vec2(size), fwidth(uv) * 0.75); }

// Les teintes des sommets sont écrites pour l'écran ; le rendu riche calcule en lumière réelle.
vec3 real(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }
