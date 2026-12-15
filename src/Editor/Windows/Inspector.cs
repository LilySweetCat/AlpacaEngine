using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using AlpacaEngine.GameObjects.Components.Particle;
using AlpacaEngine.Managers;
using ImGuiNET;

namespace AlpacaEngine.Editor.Windows;

public static class Inspector
{
    internal static bool IsOpen = true;

    private static GameObject? _editTarget;
    private static string? _editProperty;
    private static Action? _finishEdit;

    public static void Render()
    {
        // Finish the active edit when the window is hidden or the selection changes.
        if (!IsOpen || _editTarget != EditorState.Selected) FinishEdit();

        if (!IsOpen) return;

        var canDraw = ImGui.Begin("Inspector", ref IsOpen);

        if (!canDraw || !IsOpen)
        {
            FinishEdit();
            ImGui.End();
            return;
        }

        var target = EditorState.Selected;

        if (target != null)
        {
            if (EditorState.SelectedObjects.Count > 1)
                ImGui.TextWrapped($"{EditorState.SelectedObjects.Count} objects selected. Editing the last selected object.");

            ImGui.PushID(target.Id.ToString());

            var name = target.Name;
            ImGui.InputText("Name", ref target.Name, 64);
            TrackEdit(target, nameof(target.Name), name, () => target.Name, value => target.Name = value);

            var position = target.LocalPosition;
            ImGui.DragFloat3("Local Position", ref target.LocalPosition);
            TrackEdit(target, nameof(target.LocalPosition), position, () => target.LocalPosition, value => target.LocalPosition = value);

            var rotation = target.LocalRotation;
            ImGui.DragFloat3("Local Rotation (degrees)", ref target.LocalRotation);
            TrackEdit(target, nameof(target.LocalRotation), rotation, () => target.LocalRotation, value => target.LocalRotation = value);

            var scale = target.LocalScale;
            ImGui.DragFloat3("Local Scale", ref target.LocalScale);
            TrackEdit(target, nameof(target.LocalScale), scale, () => target.LocalScale, value => target.LocalScale = value);

            IComponent? componentToRemove = null;

            for (var i = 0; i < target.Components.Count; i++)
            {
                var component = target.Components[i];
                var expanded = false;
                ImGui.PushID(i);

                if (ImGui.BeginTable("ComponentHeader", 2))
                {
                    var menuWidth = ImGui.CalcTextSize("...").X + ImGui.GetStyle().FramePadding.X * 2;
                    ImGui.TableSetupColumn("Component", ImGuiTableColumnFlags.WidthStretch);
                    ImGui.TableSetupColumn("Menu", ImGuiTableColumnFlags.WidthFixed, menuWidth);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    expanded = ImGui.CollapsingHeader(component.GetType().Name, ImGuiTreeNodeFlags.DefaultOpen);
                    ImGui.TableNextColumn();

                    if (ImGui.Button("...")) ImGui.OpenPopup("ComponentMenu");

                    if (ImGui.BeginPopup("ComponentMenu"))
                    {
                        if (ImGui.MenuItem("Remove")) componentToRemove = component;

                        ImGui.EndPopup();
                    }

                    ImGui.EndTable();
                }

                if (expanded && componentToRemove != component) component.DrawOnInspector();

                ImGui.PopID();
            }

            // Keep component indices stable while drawing their controls and popup IDs.
            if (componentToRemove != null) EditorState.RemoveComponent(target, componentToRemove);

            if (ImGui.Button("Add Component")) ImGui.OpenPopup("AddComponentPopup");

            if (ImGui.BeginPopup("AddComponentPopup"))
            {
                if (ImGui.MenuItem("ModelRenderComponent"))
                    EditorState.AddComponent(target, new ModelRenderComponent());

                if (ImGui.MenuItem("ParticleSystemComponent"))
                    EditorState.AddComponent(target, new ParticleSystemComponent());

                ImGui.EndPopup();
            }

            ImGui.PopID();
        }

        ImGui.End();
    }

    internal static void TrackEdit<T>(GameObject target, string property, T before, Func<T> getValue, Action<T> setValue)
    {
        if (ImGui.IsItemActivated())
        {
            FinishEdit();
            _editTarget = target;
            _editProperty = property;
            _finishEdit = () => CommandManager.RecordChange(setValue, before, getValue());
        }

        if (ImGui.IsItemDeactivated() && _editProperty == property) FinishEdit();
    }

    internal static void FinishEdit(bool record = true)
    {
        if (record) _finishEdit?.Invoke();

        _finishEdit = null;
        _editTarget = null;
        _editProperty = null;
    }

}
