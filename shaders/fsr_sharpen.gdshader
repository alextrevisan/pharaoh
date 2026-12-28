shader_type canvas_item;
// Second pass of AMD FidelityFX Super Resolution 1.0 (RCAS): sharpens what is below as much as each place allows, and
// less where there is noise. After the algorithm of ffx_fsr1.h. Copyright (c) 2021 Advanced Micro Devices, Inc.
// MIT License: see NOTICE.md.

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;
uniform float softness : hint_range(0.0, 2.0) = 0.2; // each unit halves the effect

float brightness_of(vec3 colour) {
	return colour.g + 0.5 * (colour.r + colour.b);
}

void fragment() {
	const float most = 0.25 - 1.0 / 16.0, tiny = 1.0 / 4096.0;
	vec3 up = textureLod(screen, SCREEN_UV - vec2(0.0, SCREEN_PIXEL_SIZE.y), 0.0).rgb;
	vec3 left = textureLod(screen, SCREEN_UV - vec2(SCREEN_PIXEL_SIZE.x, 0.0), 0.0).rgb;
	vec3 middle = textureLod(screen, SCREEN_UV, 0.0).rgb;
	vec3 right = textureLod(screen, SCREEN_UV + vec2(SCREEN_PIXEL_SIZE.x, 0.0), 0.0).rgb;
	vec3 down = textureLod(screen, SCREEN_UV + vec2(0.0, SCREEN_PIXEL_SIZE.y), 0.0).rgb;

	vec3 least_around = min(min(up, left), min(right, down));
	vec3 most_around = max(max(up, left), max(right, down));
	vec3 to_black = min(least_around, middle) / max(4.0 * most_around, vec3(tiny));
	vec3 to_white = (1.0 - max(most_around, middle)) / min(4.0 * least_around - 4.0, vec3(-tiny));
	vec3 lobes = max(-to_black, to_white);
	float lobe = max(-most, min(max(lobes.r, max(lobes.g, lobes.b)), 0.0)) * exp2(-softness);

	float a = brightness_of(up), b = brightness_of(left), c = brightness_of(middle), d = brightness_of(right), e = brightness_of(down);
	float range = max(max(max(a, b), max(d, e)), c) - min(min(min(a, b), min(d, e)), c);
	float noise = clamp(abs(0.25 * (a + b + d + e) - c) / max(range, tiny), 0.0, 1.0);
	lobe *= 1.0 - 0.5 * noise;

	COLOR = vec4((middle + lobe * (up + left + right + down)) / (4.0 * lobe + 1.0), 1.0);
}
