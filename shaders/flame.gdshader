shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
// Flamme peinte par le calcul : une goutte déformée par un bruit qui monte, du blanc au rouge.

uniform sampler2D noise : repeat_enable, filter_linear;

varying float seed;

void vertex() {
	// Toujours verticale et tournée vers la caméra, quelle que soit l'inclinaison de la torche.
	vec3 origin = MODEL_MATRIX[3].xyz;
	float size = length(MODEL_MATRIX[1].xyz);
	vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), CAMERA_POSITION_WORLD - origin + vec3(0.001, 0.0, 0.0)));
	vec3 world = origin + (right * VERTEX.x + vec3(0.0, 1.0, 0.0) * VERTEX.y) * size;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
	seed = 0.0;
}

void fragment() {
	vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y);       // x de -1 à 1, y de 0 (pied) à 1 (pointe)
	float t = TIME;
	float a = texture(noise, vec2(p.x * 0.16 + 0.3, p.y * 0.22 - t * 0.42)).b;
	float b = texture(noise, vec2(p.x * 0.33 + 0.7, p.y * 0.45 - t * 0.83)).b;
	float turbulence = a * 0.65 + b * 0.35 - 0.5;
	// La pointe ondule plus que le pied.
	p.x += turbulence * 1.5 * p.y + sin(t * 5.3 + p.y * 4.0) * 0.12 * p.y;
	float height = p.y + turbulence * 0.45 * p.y;
	float width = 0.78 * pow(clamp(height * 5.0, 0.0, 1.0), 0.6) * pow(clamp(1.02 - height, 0.0, 1.0), 0.75);
	float heat = clamp((width - abs(p.x)) / 0.42, 0.0, 1.0) * smoothstep(0.0, 0.05, p.y);
	vec3 c = mix(vec3(0.75, 0.08, 0.01), vec3(1.0, 0.40, 0.04), smoothstep(0.02, 0.35, heat));
	c = mix(c, vec3(1.0, 0.80, 0.25), smoothstep(0.3, 0.7, heat));
	c = mix(c, vec3(1.0, 0.97, 0.78), smoothstep(0.7, 1.0, heat * (1.15 - p.y * 0.6)));
	float body = smoothstep(0.0, 0.22, heat);
	ALBEDO = c * body;
	ALPHA = body * 0.75;                              // un peu de lumière s'ajoute au décor derrière
}
