using System.Numerics;
using AlpacaEngine.Commands;
using AlpacaEngine.Editor.Windows;
using AlpacaEngine.GameObjects;
using AlpacaEngine.GameObjects.Components;
using AlpacaEngine.GameObjects.Components.Particle;
using AlpacaEngine.Managers;
using ImGuiNET;

namespace AlpacaEngine.Editor.EditorComponents;

internal sealed class ParticleGradientEditor
{
    private int _selected;
    private readonly string _editId = Guid.NewGuid().ToString();

    internal void Draw(ParticleSystemComponent system, GameObject target)
    {
        ImGui.SeparatorText("Color over lifetime");
        var keys = system.ColorOverLifetime;
        _selected = Math.Clamp(_selected, 0, Math.Max(0, keys.Length - 1));
        var origin = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight() * EditorTheme.ParticleGradientHeight;
        var markerSize = ImGui.GetFrameHeight() * EditorTheme.ParticleGradientMarkerSize;
        var width = MathF.Max(markerSize * 2, ImGui.GetContentRegionAvail().X);
        var barMin = origin + new Vector2(markerSize / 2, 0);
        var barMax = origin + new Vector2(width - markerSize / 2, height);
        var barWidth = barMax.X - barMin.X;
        var drawList = ImGui.GetWindowDrawList();

        // Checkerboard makes transparent gradient colors visible.
        var cell = height / 2;

        for (var x = 0; x < (int)MathF.Ceiling(barWidth / cell); x++)
        {
            for (var y = 0; y < 2; y++)
            {
                var min = barMin + new Vector2(x * cell, y * cell);
                var max = Vector2.Min(min + new Vector2(cell), barMax);
                var color = (x + y) % 2 == 0 ? ImGuiCol.FrameBg : ImGuiCol.Border;
                drawList.AddRectFilled(min, max, ImGui.GetColorU32(color));
            }
        }

        // Sample at pixel spacing so both color and alpha interpolate across the checkerboard.
        for (var x = 0; x < (int)MathF.Ceiling(barWidth); x++)
        {
            var color = ParticleSystemComponent.EvaluateColor(keys, (x + 0.5f) / barWidth);
            drawList.AddRectFilled(barMin + new Vector2(x, 0),
                new Vector2(MathF.Min(barMin.X + x + 1, barMax.X), barMax.Y), ImGui.GetColorU32(color));
        }

        drawList.AddRect(barMin, barMax, ImGui.GetColorU32(ImGuiCol.Border));
        ImGui.SetCursorScreenPos(barMin);
        ImGui.InvisibleButton("##GradientBar", barMax - barMin);

        if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
        {
            var time = Math.Clamp((ImGui.GetMousePos().X - barMin.X) / barWidth, 0, 1);
            AddKey(system, time);
        }

        for (var i = 0; i < keys.Length; i++)
        {
            var index = i;
            var center = new Vector2(float.Lerp(barMin.X, barMax.X, keys[i].Time), barMax.Y + markerSize / 2);
            ImGui.PushID(i);
            ImGui.SetCursorScreenPos(center - new Vector2(markerSize / 2));
            ImGui.InvisibleButton("##ColorMarker", new Vector2(markerSize));

            if (ImGui.IsItemActivated()) _selected = i;

            if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                var time = Math.Clamp((ImGui.GetMousePos().X - barMin.X) / barWidth,
                    i == 0 ? 0 : keys[i - 1].Time, i == keys.Length - 1 ? 1 : keys[i + 1].Time);
                var changed = (ParticleColorKey[])keys.Clone();
                changed[i] = changed[i] with { Time = time };
                system.ColorOverLifetime = changed;
            }

            Inspector.TrackEdit(target, $"{_editId}.Marker.{index}", keys,
                () => system.ColorOverLifetime, value => system.ColorOverLifetime = value);
            var border = ImGui.GetColorU32(i == _selected ? ImGuiCol.SliderGrabActive : ImGuiCol.TextDisabled);
            drawList.AddRectFilled(center - new Vector2(markerSize / 2), center + new Vector2(markerSize / 2), border);
            var inset = ImGui.GetStyle().FrameBorderSize + EditorTheme.ParticleGradientMarkerInset;
            drawList.AddRectFilled(center - new Vector2(markerSize / 2 - inset),
                center + new Vector2(markerSize / 2 - inset), ImGui.GetColorU32(keys[i].Color with { W = 1 }));

            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Lifetime: {keys[i].Time:P0}. Drag to move; select to edit color.");

            ImGui.PopID();
        }

        ImGui.SetCursorScreenPos(origin + new Vector2(0, height + markerSize + ImGui.GetStyle().ItemSpacing.Y));
        ImGui.TextDisabled("0 = birth, 1 = death. Double-click the bar to add a color.");

        if (_selected < system.ColorOverLifetime.Length)
        {
            keys = system.ColorOverLifetime;
            var time = keys[_selected].Time;
            var color = keys[_selected].Color;

            if (ImGui.SliderFloat("Lifetime fraction", ref time,
                    _selected == 0 ? 0 : keys[_selected - 1].Time,
                    _selected == keys.Length - 1 ? 1 : keys[_selected + 1].Time))
            {
                var changed = (ParticleColorKey[])keys.Clone();
                changed[_selected] = changed[_selected] with { Time = time };
                system.ColorOverLifetime = changed;
            }

            Inspector.TrackEdit(target, _editId + ".Time", keys,
                () => system.ColorOverLifetime, value => system.ColorOverLifetime = value);
            keys = system.ColorOverLifetime;

            if (ImGui.ColorEdit4("Marker color", ref color, ImGuiColorEditFlags.AlphaBar))
            {
                var changed = (ParticleColorKey[])keys.Clone();
                changed[_selected] = changed[_selected] with { Color = color };
                system.ColorOverLifetime = changed;
            }

            Inspector.TrackEdit(target, _editId + ".Color", keys,
                () => system.ColorOverLifetime, value => system.ColorOverLifetime = value);
        }

        if (ImGui.Button("Add color")) AddKey(system, 0.5f);

        ImGui.SameLine();
        ImGui.BeginDisabled(system.ColorOverLifetime.Length == 0);

        if (ImGui.Button("Remove color"))
        {
            ChangeKeys(system, system.ColorOverLifetime.Where((_, i) => i != _selected).ToArray());
        }

        ImGui.EndDisabled();
        ImGui.TextDisabled("Marker alpha is multiplied by Alpha over lifetime. Empty gradient = white.");
    }

    private void AddKey(ParticleSystemComponent system, float time)
    {
        var key = new ParticleColorKey(time, ParticleSystemComponent.EvaluateColor(system.ColorOverLifetime, time));
        var keys = system.ColorOverLifetime.Append(key).OrderBy(value => value.Time).ToArray();
        ChangeKeys(system, keys);
        _selected = Array.IndexOf(keys, key);
    }

    private static void ChangeKeys(ParticleSystemComponent system, ParticleColorKey[] keys)
    {
        Inspector.FinishEdit();
        CommandManager.Do(new ChangeValueCommand<ParticleColorKey[]>(
            value => system.ColorOverLifetime = value, system.ColorOverLifetime, keys));
    }
}
