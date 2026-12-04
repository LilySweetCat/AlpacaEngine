using System.Numerics;
using ImGuiNET;
using TransformGizmo = AlpacaEngine.Editor.Windows.Viewport.Gizmo.Gizmo;

namespace AlpacaEngine.Editor.Windows.Viewport;

internal static class ViewportToolbar
{
    public static void Render()
    {
        ImGui.PushID("ViewportToolbar");
        ImGui.SetNextItemWidth(ComboWidth("DPI scale (native)"));
        ImGui.Combo("##PreviewResolution", ref EditorState.ResScaleIndex,
            EditorState.ResScaleLabels, EditorState.ResScaleLabels.Length);

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Preview Resolution");

        ImGui.SameLine();
        DrawGizmoButton(TransformGizmo.Operation.Move, "Move (W)");
        ImGui.SameLine();
        DrawGizmoButton(TransformGizmo.Operation.Rotate, "Rotate (E)");
        ImGui.SameLine();
        DrawGizmoButton(TransformGizmo.Operation.Scale, "Scale (R)");
        ImGui.SameLine();

        var space = TransformGizmo.Local ? 1 : 0;
        ImGui.SetNextItemWidth(ComboWidth("World"));

        if (ImGui.Combo("##Axes", ref space, "World\0Local\0"))
        {
            TransformGizmo.Cancel();
            TransformGizmo.Local = space == 1;
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Gizmo axes: World or Local. Individual Origins uses each object's local axes; other pivots use the active object's axes.");

        ImGui.SameLine();

        var pivot = (int)TransformGizmo.Pivot;
        ImGui.SetNextItemWidth(ComboWidth("Individual Origins"));

        if (ImGui.Combo("##Pivot", ref pivot, "Selection Center\0Individual Origins\0Active Object\0"))
        {
            TransformGizmo.Cancel();
            TransformGizmo.Pivot = (TransformGizmo.PivotPoint)pivot;
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Pivot: Selection Center: average world position. Individual Origins: each object's origin. Active Object: last selected origin.");

        ImGui.SameLine();

        if (ImGui.Button("...")) ImGui.OpenPopup("ViewportOptions");

        if (ImGui.BeginPopup("ViewportOptions"))
        {
            if (ImGui.MenuItem("Show statistics", "", Windows.Viewport.Viewport.ShowStatistics))
                Windows.Viewport.Viewport.ShowStatistics = !Windows.Viewport.Viewport.ShowStatistics;

            ImGui.EndPopup();
        }

        ImGui.PopID();
    }

    private static float ComboWidth(string longestLabel) =>
        ImGui.CalcTextSize(longestLabel).X + ImGui.GetStyle().FramePadding.X * 2 + ImGui.GetFrameHeight();

    private static void DrawGizmoButton(TransformGizmo.Operation operation, string tooltip)
    {
        var selected = TransformGizmo.Mode == operation;

        if (selected) ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonActive]);

        var size = ImGui.GetFrameHeight();

        if (ImGui.Button($"##{operation}", new Vector2(size)))
        {
            TransformGizmo.Cancel();
            TransformGizmo.Mode = operation;
        }

        if (selected) ImGui.PopStyleColor();

        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tooltip);

        var center = (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) * 0.5f;
        // Use button-relative geometry so icons follow the UI font size without an icon font.
        var radius = size * 0.28f;
        var thickness = MathF.Max(1, size * 0.07f);
        var color = ImGui.GetColorU32(ImGuiCol.Text);
        var drawList = ImGui.GetWindowDrawList();

        switch (operation)
        {
            case TransformGizmo.Operation.Move:
                DrawArrow(drawList, center, center + new Vector2(radius, 0), color, thickness);
                DrawArrow(drawList, center, center - new Vector2(radius, 0), color, thickness);
                DrawArrow(drawList, center, center + new Vector2(0, radius), color, thickness);
                DrawArrow(drawList, center, center - new Vector2(0, radius), color, thickness);
                break;

            case TransformGizmo.Operation.Rotate:
                // Leave a quarter-turn gap to make the arrowhead readable at toolbar size.
                drawList.PathArcTo(center, radius, 0, MathF.PI * 1.5f);
                drawList.PathStroke(color, ImDrawFlags.None, thickness);
                DrawArrow(drawList, center - new Vector2(radius * 0.5f, radius),
                    center - new Vector2(0, radius), color, thickness);
                break;

            case TransformGizmo.Operation.Scale:
                var offset = new Vector2(radius * 0.65f, -radius * 0.65f);
                var halfBox = new Vector2(radius * 0.35f);
                drawList.AddLine(center - offset, center + offset, color, thickness);
                drawList.AddRectFilled(center - offset - halfBox, center - offset + halfBox, color);
                drawList.AddRectFilled(center + offset - halfBox, center + offset + halfBox, color);
                break;
        }
    }

    private static void DrawArrow(ImDrawListPtr drawList, Vector2 start, Vector2 end, uint color, float thickness)
    {
        var direction = Vector2.Normalize(end - start);
        var headLength = thickness * 2;
        var baseCenter = end - direction * headLength;
        var side = new Vector2(-direction.Y, direction.X) * headLength * 0.6f;
        drawList.AddLine(start, baseCenter, color, thickness);
        drawList.AddTriangleFilled(end, baseCenter + side, baseCenter - side, color);
    }
}
