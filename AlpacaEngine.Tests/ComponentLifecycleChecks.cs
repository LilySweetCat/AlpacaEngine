using System.Numerics;
using AlpacaEngine;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;

internal static class ComponentLifecycleChecks
{
    public static void Run()
    {
        var at60Fps = Simulate(60, 1);
        var at120Fps = Simulate(120, 2);

        if (Vector3.Distance(at60Fps, Vector3.UnitX) > 0.0001f
            || Vector3.Distance(at120Fps, Vector3.UnitX) > 0.0001f)
        {
            throw new Exception("One second of movement must be independent of frame rate and render count.");
        }

        Console.WriteLine("Component lifecycle checks passed.");
    }

    private static Vector3 Simulate(int framesPerSecond, int rendersPerFrame)
    {
        var root = new GameObject { Components = [new MovingComponent()] };
        var child = new GameObject { Components = [new MovingComponent()] };
        root.Children = [child];

        var scene = new Scene { GameObjects = [root] };

        for (var frame = 0; frame < framesPerSecond; frame++)
        {
            scene.Process(1f / framesPerSecond);

            for (var render = 0; render < rendersPerFrame; render++)
            {
                root.Render();
                child.Render();
            }

        }

        if (Vector3.Distance(root.LocalPosition, child.LocalPosition) > 0.0001f)
        {
            throw new Exception("Root and nested objects must receive the same simulation time.");
        }

        return child.LocalPosition;
    }

    private sealed class MovingComponent : IComponent
    {
        public IComponent Copy() => new MovingComponent();

        public void DrawOnInspector() { }

        public void Process(GameObject gameObject, float deltaTime)
        {
            gameObject.LocalPosition += Vector3.UnitX * deltaTime;
        }

        public void Render(GameObject gameObject) { }

        public void RenderOnSelected(GameObject gameObject) { }
    }
}
