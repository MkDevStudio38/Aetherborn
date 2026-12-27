shader_type canvas_item;
// Les terres parcourues sont en couleurs ; le reste n'est qu'un croquis sur parchemin.

uniform sampler2D parcouru : filter_linear, repeat_disable;

void fragment() {
	vec4 carte = texture(TEXTURE, UV);
	// L'alpha de l'image contient le croquis : clair sur terre, sombre en mer et le long des côtes.
	vec3 croquis = mix(vec3(0.21, 0.17, 0.13), vec3(0.76, 0.67, 0.50), carte.a);
	float vu = smoothstep(0.3, 0.7, texture(parcouru, UV).r);
	COLOR = vec4(mix(croquis, carte.rgb, vu), 1.0);
}
