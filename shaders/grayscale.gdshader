shader_type canvas_item;
// Shows what is below without colour, or the texture itself if it has one of its own.

uniform bool of_screen = false;
uniform sampler2D screen : hint_screen_texture, filter_nearest;

void fragment() {
	vec4 colour = of_screen ? textureLod(screen, SCREEN_UV, 0.0) : COLOR;
	COLOR = vec4(vec3(dot(colour.rgb, vec3(0.299, 0.587, 0.114))), colour.a);
}
