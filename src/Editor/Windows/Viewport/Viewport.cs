using System.Numerics;
using ImGuiNET;
using Raylib_cs;
using rlImGui_cs;

namespace AlpacaEngine.Editor.Windows.Viewport;

public static class Viewport
{
    internal static bool IsOpen = true;
    internal static bool IsFocused { get; private set; }
    internal static bool ShowStatistics { get; set; }

    public static void Render()
    {
        if (!IsOpen)
        {
            ResetInteraction();
            return;
        }

        var canDraw = ImGui.Begin("3D Viewport", ref IsOpen);

        if (!canDraw || !IsOpen)
        {
            ResetInteraction();
            ImGui.End();
            return;
        }

        IsFocused = ImGui.IsWindowFocused();

        ViewportToolbar.Render();

        if (!ImGui.IsWindowCollapsed())
        {
            var avail = ImGui.GetContentRegionAvail();

            // Min size: ignore tiny leftovers of a collapsed panel.
            if (avail is { X: >= 16, Y: >= 16 }) EditorState.PendingSize = avail;
        }

        rlImGui.ImageRenderTextureFit(EditorState.ViewTexture, false);

        var hovered = ImGui.IsItemHovered();
        EditorState.ViewportHovered = hovered;

        // The image has no keyboard navigation of its own; clicking it focuses the viewport.
        if (hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) ImGui.SetWindowFocus();

        // The image rect must be captured before the gizmo draws its own items on top.
        var imageMin = ImGui.GetItemRectMin();
        var imageMax = ImGui.GetItemRectMax();
        var mouse = ImGui.GetMousePos();

        // Ctrl-click belongs to selection, even when the cursor is over a gizmo handle.
        var gizmoUsed = Windows.Viewport.Gizmo.Gizmo.Draw(ImGui.GetIO().KeyCtrl && !Windows.Viewport.Gizmo.Gizmo.IsDragging ? null : EditorState.Selected,
            EditorState.CurrentCamera, imageMin, imageMax, hovered);

        // A plain click (no gizmo, no camera orbit with Alt) picks the object under the cursor.
        if (hovered && !gizmoUsed && ImGui.IsMouseClicked(ImGuiMouseButton.Left)
            && !Raylib.IsKeyDown(KeyboardKey.LeftAlt))
        {
            var ray = Picking.GetMouseRay(mouse, imageMin, imageMax, EditorState.CurrentCamera);
            EditorState.Select(Picking.PickAtMouse(ray), ImGui.GetIO().KeyCtrl);
        }

        if (ShowStatistics) DrawStatistics(imageMin, imageMax);

        HandleDelete();

        ImGui.End();
    }

    private static void ResetInteraction()
    {
        IsFocused = false;
        Windows.Viewport.Gizmo.Gizmo.Cancel();
        EditorState.ViewportHovered = false;
    }

    private static void DrawStatistics(Vector2 imageMin, Vector2 imageMax)
    {
        var text = $"FPS: {Raylib.GetFPS()}";
        var style = ImGui.GetStyle();
        var position = imageMin + style.WindowPadding;
        var size = ImGui.CalcTextSize(text) + style.FramePadding * 2;
        var drawList = ImGui.GetWindowDrawList();

        // Draw over the scene without creating a widget that could intercept viewport clicks.
        drawList.PushClipRect(imageMin, imageMax, true);
        drawList.AddRectFilled(position, position + size,
            ImGui.GetColorU32(EditorTheme.ViewportStatisticsBackground), style.FrameRounding);
        drawList.AddText(position + style.FramePadding,
            ImGui.GetColorU32(EditorTheme.ViewportStatisticsText), text);
        drawList.PopClipRect();
    }

    internal static void HandleDelete()
    {
        if (ImGui.IsWindowFocused() && !ImGui.IsAnyItemActive()
            && !ImGui.GetIO().WantTextInput && !Windows.Viewport.Gizmo.Gizmo.IsDragging
            && !ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopupId | ImGuiPopupFlags.AnyPopupLevel)
            && ImGui.IsKeyPressed(ImGuiKey.Delete, false)
            && EditorState.Selected != null)
        {
            EditorState.DeleteGameObject(EditorState.Selected);
        }
    }

}
