using System.Numerics;
using System.Text.Json;
using AlpacaEngine;
using AlpacaEngine.Editor;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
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
        CheckRendering();
        Console.WriteLine("Particle simulation, serialization, Inspector and GPU checks passed.");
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
        system.StartColor = system.EndColor = new Vector4(1, 0, 0, 0.5f);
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

            CheckInspector(owner);
        }
        finally
        {
            Raylib.UnloadRenderTexture(target);
            ParticleRenderer.Unload();
            Raylib.CloseWindow();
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
        }
        finally
        {
            ImGui.DestroyContext(context);
        }

    }
}
