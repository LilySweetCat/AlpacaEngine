#version 330

in vec2 fragTexCoord;
in vec4 fragColor;
out vec4 finalColor;

void main()
{
    // A soft circular flake is sufficient for the first snow preview.
    float radius = length(fragTexCoord * 2.0 - 1.0);
    float alpha = fragColor.a * (1.0 - smoothstep(0.25, 1.0, radius));

    if (alpha < 0.001) discard;

    finalColor = vec4(fragColor.rgb, alpha);
}
