shader_type canvas_item;

// Debanding shader based on multi-scale sampling and dithering.
// Helps to remove "color banding" artifacts from gradients.

uniform float strength : hint_range(0.0, 1.0) = 0.5;
uniform float range : hint_range(1.0, 64.0) = 16.0;
uniform int iterations : hint_range(1, 16) = 4;
uniform float dither_amount : hint_range(0.0, 1.0) = 0.02;
uniform float blur_amount : hint_range(0.0, 5.0) = 0.5;

// Pseudo-random function
float rand(vec2 co) {
    return fract(sin(dot(co.xy ,vec2(12.9898,78.233))) * 43758.5453);
}

// Interleaved Gradient Noise (IGN)
// Better than simple rand for debanding
float ign(vec2 v) {
    vec3 magic = vec3(0.06711056, 0.00583715, 52.9829189);
    return fract(magic.z * fract(dot(v, magic.xy)));
}

void fragment() {
    vec4 col = texture(TEXTURE, UV);
    vec3 orig = col.rgb;
    
    // Initial blur to soften pixelation
    if (blur_amount > 0.0) {
        vec3 blurred = vec3(0.0);
        float samples = 0.0;
        for (float x = -1.0; x <= 1.0; x += 1.0) {
            for (float y = -1.0; y <= 1.0; y += 1.0) {
                vec2 offset = vec2(x, y) * blur_amount * TEXTURE_PIXEL_SIZE;
                blurred += texture(TEXTURE, UV + offset).rgb;
                samples += 1.0;
            }
        }
        orig = blurred / samples;
    }
    
    // We'll accumulate a smoother color
    vec3 smooth_col = orig;
    
    // Screen-space coordinates for the noise
    vec2 screen_uv = SCREEN_UV * 1.0 / SCREEN_PIXEL_SIZE;
    float seed = ign(screen_uv);
    
    // Sample multiple neighbors at random distances and angles
    for (int i = 0; i < iterations; i++) {
        // Random angle and distance
        float angle = rand(vec2(seed, float(i))) * 6.2831853;
        float dist = rand(vec2(float(i), seed)) * range;
        
        vec2 offset = vec2(cos(angle), sin(angle)) * dist * TEXTURE_PIXEL_SIZE;
        
        vec3 sample1 = texture(TEXTURE, UV + offset).rgb;
        vec3 sample2 = texture(TEXTURE, UV - offset).rgb;
        
        // We only mix if the difference is small (likely part of the same band)
        // This preserves intentional sharp edges.
        float diff1 = distance(orig, sample1);
        float diff2 = distance(orig, sample2);
        
        // Threshold for "same band" - can be tuned
        float threshold = 0.05; 
        
        if (diff1 < threshold) {
            smooth_col += sample1;
        } else {
            smooth_col += orig;
        }
        
        if (diff2 < threshold) {
            smooth_col += sample2;
        } else {
            smooth_col += orig;
        }
    }
    
    // Final average
    smooth_col /= float(iterations * 2 + 1);
    
    // Mix based on strength
    col.rgb = mix(orig, smooth_col, strength);
    
    // Add dithering to mask any remaining steps
    // Using UV * textureSize for dither seed
    vec2 tex_size = vec2(textureSize(TEXTURE, 0));
    float dither = ign(UV * tex_size) - 0.5;
    col.rgb += dither * dither_amount;
    
    COLOR = col;
}
