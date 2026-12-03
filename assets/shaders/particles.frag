#version 330

in vec2 fragTexCoord;
in vec4 fragColor;
out vec4 finalColor;
uniform sampler2D texture0;
uniform int hasTexture;

void main()
{
    vec4 surface;

    if (hasTexture != 0)
    {
        surface = texture(texture0, fragTexCoord);
    }
    else
    {
        // Keep the original soft circle when no texture is available.
        float radius = length(fragTexCoord * 2.0 - 1.0);
        surface = vec4(1.0, 1.0, 1.0, 1.0 - smoothstep(0.25, 1.0, radius));
    }

    finalColor = surface * fragColor;

    if (finalColor.a < 0.001) discard;
}
