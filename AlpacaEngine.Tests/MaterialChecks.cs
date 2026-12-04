#nullable enable
using System.Numerics;
using System.Text.Json;
using AlpacaEngine;
using AlpacaEngine.Editor;
using AlpacaEngine.Editor.Windows;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using AlpacaEngine.Managers;
using AlpacaEngine.Rendering;
using Raylib_cs;
using ImGuiNET;

internal static class MaterialChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static unsafe void Run()
    {
        var previousDirectory = EditorState.WorkingDirectory;
        var folder = Path.Combine(Path.GetTempPath(), "AlpacaMaterials-" + Guid.NewGuid());
        Directory.CreateDirectory(folder);

        try
        {
            EditorState.WorkingDirectory = folder;
            EditorState.CurrentScene = new Scene();
            EditorState.AddModel();
            var owner = EditorState.Selected!;
            var renderer = (ModelRenderComponent)owner.Components.Single();
            Check(owner.Name == "Model" && renderer.ModelPath == "", "Model preset selects an empty renderer");
            CommandManager.Undo();
            EditorState.ValidateSelection();
            Check(EditorState.CurrentScene.GameObjects.Count == 0 && EditorState.Selected == null, "Undo model preset");
            CommandManager.Redo();
            EditorState.Selected = owner;
            renderer.ModelPath = "test.obj";
            renderer.MaterialOverrides[1] = new MaterialOverride
            {
                BaseColor = new Vector4(0.2f, 0.4f, 0.6f, 1), AlbedoTexturePath = "green.png"
            };
            renderer.MaterialOverrides[99] = new MaterialOverride { AlbedoTexturePath = "" };
            EditorState.DuplicateSelection();
            var copy = (ModelRenderComponent)EditorState.Selected!.Components.Single();
            copy.MaterialOverrides[1] = copy.MaterialOverrides[1] with { BaseColor = Vector4.One };
            Check(renderer.MaterialOverrides[1].BaseColor != Vector4.One, "Copied overrides are independent");
            CommandManager.Undo();
            EditorState.SaveScene();
            EditorState.OpenScene(EditorState.CurrentScenePath!);
            var loaded = (ModelRenderComponent)EditorState.CurrentScene.GameObjects.Single().Components.Single();
            Check(loaded.MaterialOverrides[1] == renderer.MaterialOverrides[1]
                && loaded.MaterialOverrides[99].AlbedoTexturePath == "", "Overrides survive scene round trip");

            foreach (var data in new[] { "null", "{\"0\":null}", "{\"-1\":{}}" })
            {
                var path = Path.Combine(folder, "invalid.scene");
                File.WriteAllText(path, "{\"GameObjects\":[{\"Components\":[{\"$type\":\"modelRenderer\",\"MaterialOverrides\":" + data + "}]}]}");
                var scene = EditorState.CurrentScene;

                try
                {
                    EditorState.OpenScene(path);
                    throw new Exception("Invalid material settings accepted");
                }
                catch (JsonException) { }

                Check(EditorState.CurrentScene == scene, "Invalid scene preserves active scene");
            }

            RunGpuChecks(folder);
        }
        finally
        {
            EditorState.WorkingDirectory = previousDirectory;
            Directory.Delete(folder, true);
        }

        Console.WriteLine("Material preset, duplication, serialization and GPU slot isolation checks passed.");
    }

    private static unsafe void RunGpuChecks(string folder)
    {
        File.WriteAllText(Path.Combine(folder, "test.mtl"), "newmtl Left\nKd 1 0 0\nnewmtl Right\nKd 0 0 1\n");
        File.WriteAllText(Path.Combine(folder, "test.obj"), """
            mtllib test.mtl
            v -1 -0.5 0
            v 0 -0.5 0
            v 0 0.5 0
            v -1 0.5 0
            v 1 -0.5 0
            v 1 0.5 0
            vn 0 0 1
            usemtl Left
            f 1//1 2//1 3//1
            f 1//1 3//1 4//1
            usemtl Right
            f 2//1 5//1 6//1
            f 2//1 6//1 3//1
            """);
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
        Raylib.InitWindow(128, 128, "Material checks");
        var target = Raylib.LoadRenderTexture(128, 128);

        try
        {
            var image = Raylib.GenImageColor(2, 2, Color.Green);
            Raylib.ExportImage(image, Path.Combine(folder, "green.png"));
            Raylib.UnloadImage(image);
            Check(ModelManager.TryGet(Path.Combine(folder, "test.obj"), out var model), "Load two-slot model");
            Check(model.MeshCount == 2 && model.MeshMaterial[0] != model.MeshMaterial[1], "Distinct material slots");
            var slot = model.MeshMaterial[0];
            var original = model.Materials[slot].Maps[(int)MaterialMapIndex.Albedo];
            var shader = model.Materials[slot].Shader;
            var camera = new Camera3D
            {
                Position = new Vector3(0, 0, 4), Target = Vector3.Zero, Up = Vector3.UnitY,
                FovY = 2.5f, Projection = CameraProjection.Orthographic
            };

            (Color Left, Color Right) Render(IReadOnlyDictionary<int, MaterialOverride>? settings)
            {
                Raylib.BeginTextureMode(target);
                Raylib.ClearBackground(Color.Magenta);
                Raylib.BeginMode3D(camera);
                SceneLighting.DrawModel(model, new GameObject(), Color.White, settings);
                Raylib.EndMode3D();
                Raylib.EndTextureMode();
                var pixels = Raylib.LoadImageFromTexture(target.Texture);
                var result = (Raylib.GetImageColor(pixels, 40, 64), Raylib.GetImageColor(pixels, 88, 64));
                Raylib.UnloadImage(pixels);
                Check(model.Materials[slot].Maps[(int)MaterialMapIndex.Albedo].Color.Equals(original.Color)
                    && model.Materials[slot].Maps[(int)MaterialMapIndex.Albedo].Texture.Id == original.Texture.Id
                    && model.Materials[slot].Shader.Id == shader.Id, "Draw restores shared materials");
                return result;
            }

            var settings = new Dictionary<int, MaterialOverride>
            {
                [slot] = new() { BaseColor = new Vector4(1, 1, 0, 1), AlbedoTexturePath = "" },
                [99] = new() { BaseColor = Vector4.One }
            };
            var changed = Render(settings);
            Check(changed.Left.R > 250 && changed.Left.G > 250 && changed.Left.B < 5
                && changed.Right.B > 250 && changed.Right.R < 5, "Only the selected slot changes without lighting");
            var inherited = Render(null);
            Check(inherited.Left.R > 250 && inherited.Left.G < 5, "Next object inherits original material");
            SceneLighting.Initialize();
            SceneLighting.Prepare(new Scene());
            settings[slot] = new() { BaseColor = Vector4.One, AlbedoTexturePath = "green.png" };
            var textured = Render(settings);
            Check(textured.Left.G > 220 && textured.Left.R < 5, "Override texture uses lighting shader");
            Check(TextureManager.TryGet("green.png", out var texture)
                && TextureManager.TryGet(Path.Combine(folder, "green.png"), out var same) && texture.Id == same.Id,
                "Texture paths share one cached GPU resource");
            settings[slot] = settings[slot] with { BaseColor = new Vector4(1, 0.5f, 1, 1) };
            Check(Math.Abs(Render(settings).Left.G - textured.Left.G / 2) < 3, "Color multiplies albedo");
            settings[slot] = new() { AlbedoTexturePath = "missing.png" };
            Check(Render(settings).Left.R > 250, "Missing texture falls back to model");
            File.Copy(Path.Combine(folder, "green.png"), Path.Combine(folder, "missing.png"));
            TextureManager.Retry(Path.Combine(folder, "missing.png"));
            Check(TextureManager.TryGet("missing.png", out _), "Retry loads missing texture after recovery");
            SceneLighting.Prepare(new Scene { GameObjects = [new GameObject
            {
                Components = [new SunLightSourceComponent { Ambient = 0.5f, Intensity = 0 }]
            }] });
            settings[slot] = new() { BaseColor = Vector4.One, AlbedoTexturePath = "green.png" };
            Check(Math.Abs(Render(settings).Left.G - textured.Left.G / 2) < 3, "Sun ambient lights override texture");
            RunInspectorChecks();
        }
        finally
        {
            ModelManager.UnloadAll();
            TextureManager.UnloadAll();
            SceneLighting.Unload();
            Raylib.UnloadRenderTexture(target);
            Raylib.CloseWindow();
        }
    }
    private static unsafe void RunInspectorChecks()
    {
        var context = ImGui.CreateContext();
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(700, 650);
        io.DeltaTime = 1f / 60f;
        io.NativePtr->IniFilename = null;
        io.Fonts.GetTexDataAsRGBA32(out nint _, out _, out _, out _);
        var renderer = new ModelRenderComponent();
        var owner = new GameObject { Components = [renderer] };
        EditorState.CurrentScene = new Scene { GameObjects = [owner] };
        EditorState.Selected = owner;

        float Frame(Vector2 mouse, bool down)
        {
            io.AddMousePosEvent(mouse.X, mouse.Y);
            io.AddMouseButtonEvent(0, down);
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(io.DisplaySize);
            ImGui.Begin("Material checks", ImGuiWindowFlags.NoTitleBar);
            var start = ImGui.GetCursorPosY();
            renderer.DrawOnInspector();
            var height = ImGui.GetCursorPosY() - start;
            ImGui.End();
            ImGui.Render();
            return height;
        }

        try
        {
            var emptyHeight = Frame(Vector2.Zero, false);
            renderer.ModelPath = "test.obj";
            Check(Frame(Vector2.Zero, false) > emptyHeight + 100 && renderer.MaterialOverrides.Count == 0,
                "Material controls appear after loading without creating scene data");
            var original = new MaterialOverride { BaseColor = new Vector4(0.4f, 0.5f, 0.6f, 1) };
            renderer.MaterialOverrides[0] = original;
            Frame(Vector2.Zero, false);
            var style = ImGui.GetStyle();
            var row = ImGui.GetFrameHeightWithSpacing();
            var separator = ImGui.GetTextLineHeight() + style.SeparatorTextPadding.Y * 2 + style.ItemSpacing.Y;
            var mouse = new Vector2(45, style.WindowPadding.Y + row + ImGui.GetTextLineHeightWithSpacing()
                + separator + row + ImGui.GetFrameHeight() / 2);
            Frame(mouse, true);
            Frame(mouse + new Vector2(25, 0), true);
            Frame(mouse + new Vector2(50, 0), true);
            Frame(mouse + new Vector2(50, 0), false);
            Inspector.FinishEdit();
            var edited = renderer.MaterialOverrides[0];
            Check(edited != original && CommandManager.CanUndo, "Color widget records changes");
            CommandManager.Undo();
            Check(renderer.MaterialOverrides[0] == original && !CommandManager.CanUndo, "One drag creates one Undo");
            CommandManager.Redo();
            Check(renderer.MaterialOverrides[0] == edited, "Redo restores color");
        }
        finally
        {
            Inspector.FinishEdit();
            ImGui.DestroyContext(context);
        }
    }

}
