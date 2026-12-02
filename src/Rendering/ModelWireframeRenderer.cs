using Raylib_cs;

namespace AlpacaEngine.Rendering;

internal static class ModelWireframeRenderer
{
    private static Shader _shader;
    private static int _colorLocation;
    private static bool _initialized;

    public static unsafe void Draw(Model model, Color color)
    {
        if (!_initialized)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "assets", "shaders", "wireframe.frag");
            _shader = Raylib.LoadShader(null, path);
            _colorLocation = Raylib.GetShaderLocation(_shader, "wireColor");

            if (!Raylib.IsShaderValid(_shader) || _colorLocation < 0)
            {
                Raylib.UnloadShader(_shader);
                throw new InvalidOperationException("Could not load the model wireframe shader.");
            }

            _initialized = true;
        }

        Raylib.SetShaderValue(_shader, _colorLocation, Raylib.ColorNormalize(color), ShaderUniformDataType.Vec4);

        // Models share native material memory. Only replace shaders for this draw,
        // then restore them before another object uses the same cached model.
        var originalShaders = new Shader[model.MaterialCount];

        for (var slot = 0; slot < model.MaterialCount; slot++)
            originalShaders[slot] = model.Materials[slot].Shader;

        try
        {
            for (var slot = 0; slot < model.MaterialCount; slot++)
                model.Materials[slot].Shader = _shader;

            // The shader ignores material colors, textures, vertex colors and lighting.
            Raylib.DrawModelWires(model, System.Numerics.Vector3.Zero, 1f, Color.White);
        }
        finally
        {
            for (var slot = 0; slot < model.MaterialCount; slot++)
                model.Materials[slot].Shader = originalShaders[slot];
        }
    }

    public static void Unload()
    {
        if (!_initialized) return;

        Raylib.UnloadShader(_shader);
        _initialized = false;
    }
}
