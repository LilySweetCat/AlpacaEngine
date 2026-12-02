using AlpacaEngine;
using AlpacaEngine.Editor;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using AlpacaEngine.Managers;

internal static class ComponentRemovalChecks
{
    public static void Run()
    {
        var first = new ModelRenderComponent();
        var second = new ModelRenderComponent { ModelPath = "assets/second.glb" };
        var sun = new SunLightSourceComponent { Intensity = 2.5f };
        var target = new GameObject { Components = [first, second, sun] };
        var parent = new GameObject { Children = [target] };
        EditorState.CurrentScene = new Scene { GameObjects = [parent] };
        EditorState.Selected = target;

        EditorState.RemoveComponent(target, second);
        Check(target.Components.SequenceEqual(new IComponent[] { first, sun }),
            "Remove only the chosen instance from a nested object");
        Check(EditorState.Selected == target, "Removing a component keeps its object selected");
        CommandManager.Undo();
        Check(target.Components.SequenceEqual(new IComponent[] { first, second, sun })
            && second.ModelPath == "assets/second.glb",
            "Undo restores component order, instance and settings");

        EditorState.RemoveComponent(target, new ModelRenderComponent());
        EditorState.RemoveComponent(new GameObject { Components = [second] }, second);
        Check(!CommandManager.CanUndo && CommandManager.CanRedo,
            "Missing components and objects outside the scene preserve history");
        CommandManager.Redo();
        Check(target.Components.SequenceEqual(new IComponent[] { first, sun }), "Redo removes the same component");

        EditorState.RemoveComponent(target, sun);
        Check(!EditorState.HasSunLight, "Removing the sun updates scene lighting availability");
        CommandManager.Undo();
        Check(EditorState.HasSunLight && target.Components[1] == sun && sun.Intensity == 2.5f,
            "Undo restores the sun and its settings");
        CommandManager.Redo();
        EditorState.RemoveComponent(target, first);
        Check(target.Components.Count == 0, "Removing the last component leaves an empty object");
        CommandManager.Undo();
        Check(target.Components.Single() == first, "Undo restores the last component");
        CommandManager.Clear();

        Console.WriteLine("Component removal checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
