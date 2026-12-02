#version 330

in vec3 vertexPosition;
in vec2 vertexTexCoord;
in mat4 instanceTransform;

uniform mat4 mvp;
uniform vec3 cameraRight;
uniform vec3 cameraUp;

out vec2 fragTexCoord;
out vec4 fragColor;

void main()
{
    vec4 positionSize = instanceTransform[0];
    vec3 position = positionSize.xyz
        + (cameraRight * vertexPosition.x + cameraUp * vertexPosition.z) * positionSize.w;
    fragTexCoord = vertexTexCoord;
    fragColor = instanceTransform[1];
    gl_Position = mvp * vec4(position, 1.0);
}
