using System.Numerics;
using AlpacaEngine.Commands;
using AlpacaEngine.Editor;
using AlpacaEngine.Editor.Windows;
using AlpacaEngine.Managers;
using AlpacaEngine.Rendering;
using ImGuiNET;
using Raylib_cs;

namespace AlpacaEngine.GameObjects.Components;

public class ModelRenderComponent : IComponent
{
    public string ModelPath = "";
    public Dictionary<int, MaterialOverride> MaterialOverrides = [];
    
    private readonly Guid _editId = Guid.NewGuid();
    private readonly AssetBrowser _texturePicker = new(TextureManager.SupportedExtensions, "Select albedo texture");
    private readonly AssetBrowser _modelPicker = new(ModelManager.SupportedExtensions);
    
    private int _textureSlot;

    public IComponent Copy() => new ModelRenderComponent
    {
        ModelPath = ModelPath,
        MaterialOverrides = new Dictionary<int, MaterialOverride>(MaterialOverrides)
    };

    public void DrawOnInspector()
    {
        ImGui.TextUnformatted("Model");
        ImGui.SameLine();

        if (ImGui.Button("Select")) _modelPicker.OpenPicker(ModelPath);

        if (!string.IsNullOrWhiteSpace(ModelPath))
        {
            ImGui.SameLine();

            if (ImGui.Button("Clear"))
            {
                Inspector.FinishEdit();
                CommandManager.Do(new ChangeValueCommand<string>(value => ModelPath = value, ModelPath, ""));
            }

            ImGui.TextWrapped(ModelPath);
        }

        if (_modelPicker.DrawPicker() is { } path && path != ModelPath)
        {
            Inspector.FinishEdit();
            CommandManager.Do(new ChangeValueCommand<string>(value => ModelPath = value, ModelPath, path));
        }

        if (string.IsNullOrWhiteSpace(ModelPath)) ImGui.TextDisabled("No model selected");

        else if (AssetManager.Resolve(ModelPath) is not { } resolvedPath) ImGui.TextWrapped("Invalid model path.");

        else if (ModelManager.GetError(resolvedPath) is { } error)
        {
            ImGui.TextWrapped(error);

            if (ImGui.Button("Retry loading")) ModelManager.Retry(resolvedPath);
        }

        // Opening the Inspector does not create slots or modify the scene.
        if (TryGetModel(out var model)) DrawMaterials(model);
    }

    private unsafe void DrawMaterials(Model model)
    {
        var target = EditorState.Selected;

        if (target == null) return;

        ImGui.SeparatorText("Material Slots");
        var openTexturePicker = false;

        for (var slot = 0; slot < model.MaterialCount; slot++)
        {
            ImGui.PushID(slot);

            if (ImGui.CollapsingHeader($"Material {slot}", ImGuiTreeNodeFlags.DefaultOpen))
            {
                var materialSlot = slot;
                var before = GetOverride(slot);
                var color = before?.BaseColor
                    ?? Raylib.ColorNormalize(model.Materials[slot].Maps[(int)MaterialMapIndex.Albedo].Color);

                if (ImGui.ColorEdit4("Base Color", ref color))
                    SetOverride(slot, (GetOverride(slot) ?? new MaterialOverride()) with { BaseColor = color });

                Inspector.TrackEdit(target, $"Material.{_editId}.{slot}.BaseColor", before,
                    () => GetOverride(materialSlot), value => SetOverride(materialSlot, value));

                if (GetOverride(slot)?.BaseColor != null && ImGui.Button("Reset Color"))
                    ChangeOverride(slot, GetOverride(slot)! with { BaseColor = null });

                var texturePath = GetOverride(slot)?.AlbedoTexturePath;
                ImGui.TextUnformatted("Albedo Texture");
                ImGui.TextWrapped(texturePath == null ? "From model" : texturePath == "" ? "None" : texturePath);

                if (ImGui.Button("Select Texture"))
                {
                    Inspector.FinishEdit();
                    _textureSlot = slot;
                    openTexturePicker = true;
                }

                ImGui.SameLine();

                if (ImGui.Button("Remove Texture"))
                    ChangeOverride(slot, (GetOverride(slot) ?? new MaterialOverride()) with { AlbedoTexturePath = "" });

                if (texturePath != null && ImGui.Button("Reset Texture"))
                    ChangeOverride(slot, GetOverride(slot)! with { AlbedoTexturePath = null });

                DrawTextureError(texturePath);
            }

            ImGui.PopID();
        }

        // Open and draw at the component ID scope, outside the individual slot scopes.
        if (openTexturePicker)
            _texturePicker.OpenPicker(GetOverride(_textureSlot)?.AlbedoTexturePath ?? "");

        if (_texturePicker.DrawPicker() is { } path)
            ChangeOverride(_textureSlot, (GetOverride(_textureSlot) ?? new MaterialOverride()) with { AlbedoTexturePath = path });
    }

    private static void DrawTextureError(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;

        if (AssetManager.Resolve(path) is not { } resolvedPath)
        {
            ImGui.TextWrapped("Invalid texture path.");
            return;
        }

        if (TextureManager.TryGet(path, out _)) return;

        if (TextureManager.GetError(resolvedPath) is not { } error) return;

        ImGui.TextWrapped(error);
        ImGui.TextWrapped("Using the model's original texture until the override can be loaded.");

        if (ImGui.Button("Retry texture loading")) TextureManager.Retry(resolvedPath);
    }

    private MaterialOverride? GetOverride(int slot) => MaterialOverrides.GetValueOrDefault(slot);

    private void SetOverride(int slot, MaterialOverride? settings)
    {
        if (settings == null || (settings.BaseColor == null && settings.AlbedoTexturePath == null))
            MaterialOverrides.Remove(slot);
        else
            MaterialOverrides[slot] = settings;
    }

    private void ChangeOverride(int slot, MaterialOverride settings)
    {
        Inspector.FinishEdit();
        var before = GetOverride(slot);
        var after = settings.BaseColor == null && settings.AlbedoTexturePath == null ? null : settings;

        if (before == after) return;

        CommandManager.Do(new ChangeValueCommand<MaterialOverride?>(value => SetOverride(slot, value), before, after));
    }

    public void Process(GameObject gameObject, float deltaTime) { }

    public void Render(GameObject gameObject)
    {
        // GameObject's complete WorldMatrix is already active in the renderer.
        if (!TryGetModel(out var model)) return;

        SceneLighting.DrawModel(model, gameObject, Color.White, MaterialOverrides);
    }

    public void RenderOnSelected(GameObject gameObject)
    {
        if (!TryGetModel(out var model)) return;

        ModelWireframeRenderer.Draw(model, EditorTheme.SelectedModelWireframe);
    }

    public bool TryGetModel(out Model model)
    {
        model = default;
        return !string.IsNullOrWhiteSpace(ModelPath) && AssetManager.Resolve(ModelPath) is { } path
                                                     && ModelManager.TryGet(path, out model);
    }
}
