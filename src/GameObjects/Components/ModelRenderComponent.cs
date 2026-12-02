using System.Numerics;
using AlpacaEngine.Commands;
using AlpacaEngine.Editor;
using AlpacaEngine.Managers;
using AlpacaEngine.Rendering;
using ImGuiNET;
using Raylib_cs;

namespace AlpacaEngine.GameObjects.Components;

public class ModelRenderComponent : IComponent
{
    public string ModelPath = "";
    private readonly AssetBrowser _modelPicker = new(ModelManager.SupportedExtensions);

    public IComponent Copy() => new ModelRenderComponent { ModelPath = ModelPath };

    public void DrawOnInspector()
    {
        ImGui.TextUnformatted("Model");
        ImGui.SameLine();

        if (ImGui.Button("Select")) _modelPicker.OpenPicker(ModelPath);

        if (!string.IsNullOrWhiteSpace(ModelPath))
        {
            ImGui.SameLine();

            if (ImGui.Button("Clear"))
                CommandManager.Do(new ChangeValueCommand<string>(value => ModelPath = value, ModelPath, ""));

            ImGui.TextWrapped(ModelPath);
        }

        if (_modelPicker.DrawPicker() is { } path && path != ModelPath)
            CommandManager.Do(new ChangeValueCommand<string>(value => ModelPath = value,
                ModelPath, path));

        if (string.IsNullOrWhiteSpace(ModelPath)) ImGui.TextDisabled("No model selected");

        else if (GetResolvedPath() is not { } resolvedPath) ImGui.TextWrapped("Invalid model path.");

        else if (ModelManager.GetError(resolvedPath) is { } error)
        {
            ImGui.TextWrapped(error);

            if (ImGui.Button("Retry loading")) ModelManager.Retry(resolvedPath);
        }
    }

    public void Process(GameObject gameObject, float deltaTime) { }

    public void Render(GameObject gameObject)
    {
        // GameObject's complete WorldMatrix is already active in the renderer.
        if (!TryGetModel(out var model)) return;

        SceneLighting.DrawModel(model, gameObject, Color.White);
    }

    public void RenderOnSelected(GameObject gameObject)
    {
        if (!TryGetModel(out var model)) return;

        Raylib.DrawModelWires(model, Vector3.Zero, 1f, Color.Yellow);
    }

    private string? GetResolvedPath()
    {
        try
        {
            return Path.GetFullPath(ModelPath,
                Path.GetFullPath(EditorState.WorkingDirectory ?? Directory.GetCurrentDirectory()));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    public bool TryGetModel(out Model model)
    {
        model = default;
        return !string.IsNullOrWhiteSpace(ModelPath) && GetResolvedPath() is { } path
                                                     && ModelManager.TryGet(path, out model);
    }
}
