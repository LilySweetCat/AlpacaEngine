using System.Numerics;
using System.Text.Json;
using AlpacaEngine;
using AlpacaEngine.Editor;
using AlpacaEngine.Editor.EditorComponents;
using AlpacaEngine.Editor.Windows;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using AlpacaEngine.GameObjects.Components.Particle;
using AlpacaEngine.Managers;
using AlpacaEngine.Rendering;
using ImGuiNET;
using Raylib_cs;

internal static class ParticleChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        CheckSimulation();
        CheckGradient();
        CheckRendering();
        Console.WriteLine("Particle simulation, serialization, Inspector and GPU checks passed.");
    }

    private static void CheckGradient()
    {
        var system = MakeSystem();
        system.TexturePath = "snow.png";
        system.ColorOverLifetime = [new(0, new Vector4(1, 0, 0, 1)),
            new(0.25f, new Vector4(0, 1, 0, 0.5f)), new(1, new Vector4(0, 0, 1, 0))];
        var particle = new Particle { Age = 0.125f, Lifetime = 1 };
        Check(Vector4.Distance(system.GetColor(particle), new Vector4(0.5f, 0.5f, 0, 0.75f)) < 0.0001f,
            "Color and alpha interpolate using each marker's lifetime fraction");
        system.AlphaOverLifetime = [new(0, 0.5f)];
        Check(Math.Abs(system.GetColor(particle).W - 0.375f) < 0.0001f,
            "Gradient alpha multiplies the independent alpha curve");
        Check(ParticleSystemComponent.EvaluateColor([], 0.5f) == Vector4.One,
            "Empty gradient preserves texture colors");
        Check(ParticleSystemComponent.EvaluateColor([new(0.4f, Vector4.UnitX)], 1) == Vector4.UnitX,
            "A single gradient marker supplies a constant color");

        var copy = (ParticleSystemComponent)system.Copy();
        copy.ColorOverLifetime[0] = new(0, Vector4.Zero);
        Check(copy.TexturePath == system.TexturePath && system.ColorOverLifetime[0].Color.X == 1,
            "Copies retain the texture path and own independent gradient keys");
        var options = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };
        var json = JsonSerializer.Serialize<IComponent>(system, options);
        var restored = (ParticleSystemComponent)JsonSerializer.Deserialize<IComponent>(json, options)!;
        Check(restored.TexturePath == system.TexturePath && restored.ColorOverLifetime.SequenceEqual(system.ColorOverLifetime)
            && !json.Contains("StartColor") && !json.Contains("EndColor"),
            "Texture and gradient survive scene serialization without legacy colors");
        var legacy = JsonSerializer.Deserialize<ParticleSystemComponent>(
            """{"StartColor":{"X":1,"Y":0,"Z":0,"W":1},"EndColor":{"X":0,"Y":0,"Z":1,"W":0.5}}""", options)!;
        Check(legacy.ColorOverLifetime.SequenceEqual([new ParticleColorKey(0, new Vector4(1, 0, 0, 1)),
                new ParticleColorKey(1, new Vector4(0, 0, 1, 0.5f))]) && legacy.StartColor == null && legacy.EndColor == null,
            "Old scenes migrate their start/end colors to gradient endpoints");
    }

    private static ParticleSystemComponent MakeSystem() => new()
    {
        Prewarm = false,
        EmissionOffset = Vector3.Zero,
        EmissionSize = Vector2.Zero,
        Velocity = Vector3.Zero,
        AmplitudeRange = Vector2.Zero,
        LifetimeRange = new Vector2(5, 5),
        EmissionRates = [20],
        InitialSizeRange = Vector2.One,
        SizeOverLifetime = [],
        AlphaOverLifetime = []
    };

    private static void CheckSimulation()
    {
        var system = MakeSystem();
        var owner = new GameObject { Components = [system] };
        EditorState.CurrentScene = new Scene { GameObjects = [owner] };
        EditorState.AddComponent(owner, new ParticleSystemComponent());
        Check(owner.Components.Count == 2, "Particle systems can be added to ordinary GameObjects");
        CommandManager.Undo();
        Check(owner.Components.Count == 1, "Adding a particle system supports Undo");
        CommandManager.Redo();
        Check(owner.Components.Count == 2, "Adding a particle system supports Redo");

        for (var i = 0; i < 60; i++) system.Process(owner, 1f / 60);

        Check(system.Particles.Count == 20, "Emission accumulates fractions instead of emitting batches");
        var fast = MakeSystem();

        for (var i = 0; i < 120; i++) fast.Process(owner, 1f / 120);

        Check(fast.Particles.Count == system.Particles.Count, "Emission is independent of FPS");
        owner.LocalPosition = new Vector3(10, 0, 0);
        system.Process(owner, 0.1f);
        Check(system.Particles[0].Position == Vector3.Zero && system.Particles[^1].Position.X == 10,
            "Moving the emitter moves new births, not existing particles");

        var rates = new ParticleSystemComponent();
        Check(rates.GetEmissionRate(0.5) == 25 && rates.GetEmissionRate(1.5) == 20
            && rates.GetEmissionRate(2.5) == 15 && rates.GetEmissionRate(3) == 20,
            "Emission interpolates and wraps to the first rate");
        Check(ParticleSystemComponent.Evaluate([], 0.5f) == 1
            && Math.Abs(ParticleSystemComponent.Evaluate(rates.SizeOverLifetime, 0.1f) - 0.5f) < 0.0001f,
            "An absent size curve preserves initial size; the default reaches full size at 20 percent");

        var warm = MakeSystem();
        warm.Prewarm = true;
        warm.Process(owner, 0);
        Check(warm.Particles.Count is >= 99 and <= 101 && warm.Particles.Any(p => p.Age > 4),
            "Prewarm fills the system with particles of different ages");
        var copy = (ParticleSystemComponent)warm.Copy();
        copy.EmissionRates[0] = 1;
        copy.SizeOverLifetime = [new Vector2(0, 0)];
        Check(copy.Particles.Count == 0 && warm.EmissionRates[0] == 20,
            "Copies own independent settings and do not inherit live particles");

        var options = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };
        var json = JsonSerializer.Serialize<IComponent>(warm, options);
        var restored = (ParticleSystemComponent)JsonSerializer.Deserialize<IComponent>(json, options)!;
        Check(restored.Particles.Count == 0 && restored.Prewarm
            && restored.EmissionRates.SequenceEqual(warm.EmissionRates), "Only settings survive serialization");

        system.MaxParticles = 1;
        system.Restart();
        system.Process(owner, 1);
        Check(system.Particles.Count == 1, "Capacity limits particle births");
        system.EmissionRates = [];
        system.Process(owner, 6);
        Check(system.Particles.Count == 0, "Particles finish their lives when emission stops");
    }

    private static void CheckRendering()
    {
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
        Raylib.InitWindow(128, 128, "Particle checks");
        ParticleRenderer.Initialize();
        var target = Raylib.LoadRenderTexture(128, 128);
        var system = MakeSystem();
        system.EmissionRates = [60];
        system.ColorOverLifetime = [new(0, new Vector4(1, 0, 0, 0.5f))];
        system.EmissionOffset = -Vector3.UnitX;
        var owner = new GameObject { LocalPosition = Vector3.UnitX, Components = [system] };
        var scene = new Scene { GameObjects = [owner] };
        scene.Process(1f / 60);
        var camera = new Camera3D { Position = new Vector3(0, 0, 3), Target = Vector3.Zero,
            Up = Vector3.UnitY, FovY = 45, Projection = CameraProjection.Perspective };

        Color Render(bool occlude = false)
        {
            Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Black);
            Raylib.BeginMode3D(camera);

            if (occlude) Raylib.DrawCube(new Vector3(0, 0, 1), 2, 2, 0.1f, Color.Black);

            ParticleRenderer.Draw(scene, camera);
            Raylib.EndMode3D();
            Raylib.EndTextureMode();
            var pixels = Raylib.LoadImageFromTexture(target.Texture);
            var pixel = Raylib.GetImageColor(pixels, 64, 64);
            Raylib.UnloadImage(pixels);
            return pixel;
        }

        try
        {
            Check(system.Particles.Count == 1, "Rendering fixture contains one particle");
            var pixel = Render();
            Check(pixel.R is >= 120 and <= 132 && pixel.G < 5 && pixel.B < 5,
                $"Instancing carries world position, size and RGBA to the GPU (pixel: {pixel})");
            Check(Render(occlude: true).R < 5, "Opaque geometry occludes particles");
            camera.Position = new Vector3(3, 0, 0);
            Check(Render().R is >= 120 and <= 132, "Billboards face a camera viewing from the side");
            Check(system.Particles.Count == 1 && system.Particles[0].Age < 0.02f,
                "Repeated rendering does not advance the simulation");

            camera.Position = new Vector3(0, 0, 3);
            CheckTextures(system, scene, Render);
            CheckInspector(owner);
        }
        finally
        {
            Raylib.UnloadRenderTexture(target);
            ParticleRenderer.Unload();
            TextureManager.UnloadAll();
            Raylib.CloseWindow();
        }

    }

    private static void CheckTextures(ParticleSystemComponent system, Scene scene, Func<bool, Color> render)
    {
        var directory = Path.Combine(Path.GetTempPath(), "alpaca-particles-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        var previousDirectory = EditorState.WorkingDirectory;
        EditorState.WorkingDirectory = directory;

        void SaveTexture(string name, Color color)
        {
            var image = Raylib.GenImageColor(8, 8, color);
            Raylib.ExportImage(image, Path.Combine(directory, name));
            Raylib.UnloadImage(image);
        }

        try
        {
            SaveTexture("white.png", Color.White);
            SaveTexture("half.png", new Color(255, 255, 255, 128));
            SaveTexture("clear.png", Color.Blank);
            SaveTexture("green.png", Color.Green);
            system.TexturePath = "white.png";
            Check(render(false).R is >= 120 and <= 132, "White texture preserves the particle tint");
            system.TexturePath = "half.png";
            Check(render(false).R is >= 60 and <= 68, "Texture alpha multiplies gradient alpha");
            system.TexturePath = "clear.png";
            Check(render(false).R < 5, "Transparent texture pixels do not draw the billboard");
            system.TexturePath = "missing.png";
            Check(render(false).R is >= 120 and <= 132, "Missing textures fall back to the soft circle");

            system.TexturePath = "white.png";
            var middle = MakeSystem();
            middle.TexturePath = "green.png";
            middle.EmissionRates = [60];
            middle.ColorOverLifetime = [new(0, new Vector4(1, 1, 1, 0.5f))];
            var front = MakeSystem();
            front.TexturePath = "white.png";
            front.EmissionRates = [60];
            front.EmissionOffset = new Vector3(0, 0, 0.4f);
            front.ColorOverLifetime = [new(0, new Vector4(1, 0, 0, 0.5f))];
            var owner = new GameObject { Components = [middle, front] };
            owner.Process(1f / 60);
            scene.GameObjects.Add(owner);
            var pixel = render(false);
            Check(pixel.R is >= 153 and <= 165 && pixel.G is >= 52 and <= 62,
                $"Overlapping emitters retain depth order across alternating textures ({pixel})");
            scene.GameObjects.Remove(owner);
        }
        finally
        {
            system.TexturePath = "";
            EditorState.WorkingDirectory = previousDirectory;
            Directory.Delete(directory, true);
        }
    }

    private static unsafe void CheckInspector(GameObject owner)
    {
        var context = ImGui.CreateContext();

        try
        {
            var io = ImGui.GetIO();
            io.DisplaySize = new Vector2(900, 900);
            io.DeltaTime = 1f / 60;
            io.NativePtr->IniFilename = null;
            io.Fonts.GetTexDataAsRGBA32(out byte* pixels, out int width, out int height);
            EditorState.CurrentScene = new Scene { GameObjects = [owner] };
            EditorState.Selected = owner;
            ImGui.NewFrame();
            ImGui.SetNextWindowSize(io.DisplaySize);
            Inspector.Render();
            ImGui.Render();
            Check(ImGui.GetDrawData().TotalVtxCount > 0, "Particle settings render in the Inspector");
            CheckGradientInteraction(owner);
        }
        finally
        {
            ImGui.DestroyContext(context);
        }

    }

    private static void CheckGradientInteraction(GameObject owner)
    {
        var system = MakeSystem();
        var editor = new ParticleGradientEditor();
        var io = ImGui.GetIO();
        var origin = Vector2.Zero;
        var barMin = Vector2.Zero;
        var barWidth = 0f;
        var height = 0f;
        var markerSize = 0f;

        void Frame()
        {
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(new Vector2(600, 400));
            ImGui.Begin("Gradient interaction");
            // Draw uses a separator first; capture the same origin immediately after it.
            var cursor = ImGui.GetCursorPos();
            ImGui.SeparatorText("Color over lifetime");
            origin = ImGui.GetCursorScreenPos();
            height = ImGui.GetFrameHeight() * EditorTheme.ParticleGradientHeight;
            markerSize = ImGui.GetFrameHeight() * EditorTheme.ParticleGradientMarkerSize;
            barMin = origin + new Vector2(markerSize / 2, 0);
            barWidth = ImGui.GetContentRegionAvail().X - markerSize;
            ImGui.SetCursorPos(cursor);
            editor.Draw(system, owner);
            ImGui.End();
            ImGui.Render();
        }

        void Mouse(Vector2 position, bool down)
        {
            io.AddMousePosEvent(position.X, position.Y);
            io.AddMouseButtonEvent(0, down);
            Frame();
        }

        CommandManager.Clear();
        Frame();
        Frame();
        var atQuarter = barMin + new Vector2(barWidth * 0.25f, height / 2);
        Mouse(atQuarter, true);
        Mouse(atQuarter, false);
        Mouse(atQuarter, true);
        Mouse(atQuarter, false);
        Check(system.ColorOverLifetime.Length == 3 && Math.Abs(system.ColorOverLifetime[1].Time - 0.25f) < 0.01f,
            "Double-clicking the gradient inserts a marker at the cursor");
        var marker = new Vector2(atQuarter.X, barMin.Y + height + markerSize / 2);
        Mouse(marker, true);
        Mouse(new Vector2(barMin.X + barWidth * 0.6f, marker.Y), true);
        Mouse(new Vector2(barMin.X + barWidth * 0.6f, marker.Y), false);
        Check(Math.Abs(system.ColorOverLifetime[1].Time - 0.6f) < 0.01f,
            "Dragging a marker changes its lifetime fraction");
        CommandManager.Undo();
        Check(Math.Abs(system.ColorOverLifetime[1].Time - 0.25f) < 0.01f,
            "Undo restores the position before the entire marker drag");
        CommandManager.Undo();
        Check(system.ColorOverLifetime.Length == 2, "Undo removes an inserted marker");
        CommandManager.Redo();
        CommandManager.Redo();
        Check(system.ColorOverLifetime.Length == 3 && Math.Abs(system.ColorOverLifetime[1].Time - 0.6f) < 0.01f,
            "Redo restores both marker insertion and dragging");
        CommandManager.Clear();
    }
}
