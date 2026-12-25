shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
// Terrain à facettes. L'alpha des sommets donne l'exposition au ciel : 0 au fond des grottes.

uniform bool distant = false;               // maillage grossier du lointain
uniform sampler2D loaded_mask : filter_nearest, repeat_disable;
uniform float mask_half_columns = 96.0;
global uniform vec3 ambient_sky;

varying flat vec4 tint;
varying vec3 world_pos;

void vertex() {
	tint = COLOR;
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	if (distant) {
		// Le lointain s'efface là où le terrain détaillé est chargé.
		vec2 uv = (world_pos.xz / 16.0 + mask_half_columns) / (mask_half_columns * 2.0);
		if (texture(loaded_mask, uv).r > 0.5) discard;
	}
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	NORMAL = dot(facet, VERTEX) > 0.0 ? -facet : facet;     // toujours tournée vers la caméra
	ALBEDO = tint.rgb;
	float up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).y;
	EMISSION = tint.rgb * ambient_sky * (0.78 + 0.22 * up) * mix(0.05, 1.0, tint.a);

}

void light() {
	float n = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	float open = LIGHT_IS_DIRECTIONAL ? tint.a : 1.0;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR * open / PI;
}
