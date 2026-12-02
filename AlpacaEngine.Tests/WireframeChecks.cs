using System.Numerics;
using AlpacaEngine.Rendering;
using Raylib_cs;

internal static class WireframeChecks
{
    public static unsafe void Run()
    {
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
        Raylib.InitWindow(128, 128, "Wireframe checks");
        var target = Raylib.LoadRenderTexture(128, 128);
        var model = Raylib.LoadModelFromMesh(Raylib.GenMeshCube(1, 1, 1));
        var image = Raylib.GenImageColor(2, 2, Color.Black);
        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);

        try
        {
            var albedo = (int)MaterialMapIndex.Albedo;
            model.Materials[0].Maps[albedo].Color = Color.Black;
            model.Materials[0].Maps[albedo].Texture = texture;
            var originalShader = model.Materials[0].Shader;
            var camera = new Camera3D
            {
                Position = new Vector3(3, 2, 4), Target = Vector3.Zero, Up = Vector3.UnitY,
                FovY = 2, Projection = CameraProjection.Orthographic
            };

            int Render(Color tint, bool flatColor)
            {
                Raylib.BeginTextureMode(target);
                Raylib.ClearBackground(Color.White);
                Raylib.BeginMode3D(camera);

                if (flatColor) ModelWireframeRenderer.Draw(model, tint);
                else Raylib.DrawModelWires(model, Vector3.Zero, 1, tint);

                Raylib.EndMode3D();
                Raylib.EndTextureMode();
                var pixels = Raylib.LoadImageFromTexture(target.Texture);
                var matchingPixels = 0;

                try
                {
                    for (var y = 0; y < pixels.Height; y++)
                    {
                        for (var x = 0; x < pixels.Width; x++)
                        {
                            var pixel = Raylib.GetImageColor(pixels, x, y);

                            if (Math.Abs(pixel.R - tint.R) <= 2 && Math.Abs(pixel.G - tint.G) <= 2
                                && Math.Abs(pixel.B - tint.B) <= 2) matchingPixels++;
                        }
                    }
                }
                finally
                {
                    Raylib.UnloadImage(pixels);
                }

                return matchingPixels;
            }

            if (Render(Color.Red, false) != 0)
                throw new Exception("Fixture must reproduce material tint hiding the requested wireframe color.");

            // Count many matching pixels to verify visible lines rather than a single sample.
            if (Render(Color.Red, true) < 50 || Render(Color.Green, true) < 50)
                throw new Exception("Wireframe must use the requested color even with black albedo and texture.");

            if (model.Materials[0].Shader.Id != originalShader.Id
                || !model.Materials[0].Maps[albedo].Color.Equals(Color.Black)
                || model.Materials[0].Maps[albedo].Texture.Id != texture.Id)
                throw new Exception("Wireframe drawing must preserve the model's shared materials.");
        }
        finally
        {
            Raylib.UnloadModel(model);
            Raylib.UnloadTexture(texture);
            ModelWireframeRenderer.Unload();
            Raylib.UnloadRenderTexture(target);
            Raylib.CloseWindow();
        }

        Console.WriteLine("Wireframe color and material restoration GPU checks passed.");
    }
}
