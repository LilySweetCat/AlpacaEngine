using System.Numerics;
using System.Text.Json.Serialization;
using AlpacaEngine.Commands;
using AlpacaEngine.Editor;
using AlpacaEngine.Editor.EditorComponents;
using AlpacaEngine.Editor.Windows;
using AlpacaEngine.Managers;
using ImGuiNET;
using Raylib_cs;

namespace AlpacaEngine.GameObjects.Components.Particle;

public class ParticleSystemComponent : IComponent, IJsonOnDeserialized
{
    // A small fixed step keeps prewarm and ordinary simulation on the same path.
    internal const double SimulationStep = 1.0 / 120.0;
    internal const int CapacityLimit = 10000;
    internal const float LifetimeLimit = 60f;

    public Vector3 EmissionOffset = new(0, 5, 0);
    public Vector2 EmissionSize = new(8, 8);
    public Vector3 Velocity = new(0, -1, 0);
    public Vector2 LifetimeRange = new(5, 6);
    public Vector2 InitialSizeRange = new(0.04f, 0.08f);
    public Vector2 AmplitudeRange = new(0.05f, 0.25f);
    public Vector2 SwaySpeedRange = new(1, 2);
    public float[] EmissionRates = [20, 30, 10];
    public float EmissionInterval = 1;
    public Vector2[] SizeOverLifetime = [new(0, 0), new(0.2f, 1), new(1, 1)];
    public Vector2[] AlphaOverLifetime = [new(0, 0), new(0.15f, 1), new(0.8f, 1), new(1, 0)];
    public string TexturePath = "";
    public ParticleColorKey[] ColorOverLifetime = [new(0, Vector4.One), new(1, Vector4.One)];

    // Read the original scene format, then migrate it to gradient keys.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Vector4? StartColor { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Vector4? EndColor { get; set; }
    public bool Prewarm = true;
    public int MaxParticles = 2000;

    private readonly List<Components.Particle.Particle> _particles = [];
    private readonly Random _random = new();
    private bool _started;
    private double _pendingTime;
    private double _emissionTime;
    private double _spawnBudget;
    private readonly AssetBrowser _texturePicker = new(TextureManager.SupportedExtensions, "Select particle texture");
    private readonly ParticleGradientEditor _gradientEditor = new();

    internal IReadOnlyList<Components.Particle.Particle> Particles => _particles;

    public IComponent Copy() => new ParticleSystemComponent
    {
        EmissionOffset = EmissionOffset,
        EmissionSize = EmissionSize,
        Velocity = Velocity,
        LifetimeRange = LifetimeRange,
        InitialSizeRange = InitialSizeRange,
        AmplitudeRange = AmplitudeRange,
        SwaySpeedRange = SwaySpeedRange,
        EmissionRates = [.. EmissionRates],
        EmissionInterval = EmissionInterval,
        SizeOverLifetime = [.. SizeOverLifetime],
        AlphaOverLifetime = [.. AlphaOverLifetime],
        TexturePath = TexturePath,
        ColorOverLifetime = [.. ColorOverLifetime],
        Prewarm = Prewarm,
        MaxParticles = MaxParticles
    };

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (StartColor.HasValue || EndColor.HasValue)
        {
            ColorOverLifetime = [new(0, StartColor ?? Vector4.One), new(1, EndColor ?? Vector4.One)];
        }

        StartColor = null;
        EndColor = null;
    }

    public void Restart()
    {
        _particles.Clear();
        _started = false;
        _pendingTime = 0;
        _emissionTime = 0;
        _spawnBudget = 0;
    }

    public void Process(GameObject gameObject, float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0) return;

        if (!_started)
        {
            _started = true;

            if (Prewarm)
            {
                var duration = Math.Clamp(MathF.Max(LifetimeRange.X, LifetimeRange.Y), 0.01f, LifetimeLimit);
                var steps = (int)Math.Ceiling(duration / SimulationStep);

                for (var i = 0; i < steps; i++)
                {
                    Simulate(gameObject);
                }

            }

        }

        _pendingTime += deltaTime;

        while (_pendingTime + 1e-9 >= SimulationStep)
        {
            Simulate(gameObject);
            _pendingTime -= SimulationStep;
        }

    }

    private void Simulate(GameObject owner)
    {
        var step = (float)SimulationStep;

        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var particle = _particles[i];
            particle.Age += step;

            if (particle.Age >= particle.Lifetime)
            {
                _particles.RemoveAt(i);
                continue;
            }

            particle.Position += particle.Velocity * step;
            _particles[i] = particle;
        }

        // Midpoint sampling approximates the smoothly changing emission rate.
        _spawnBudget += GetEmissionRate(_emissionTime + SimulationStep / 2) * SimulationStep;
        _emissionTime += SimulationStep;
        var requested = (int)Math.Floor(_spawnBudget + 1e-9);
        _spawnBudget = Math.Max(0, _spawnBudget - requested);
        var available = Math.Max(0, Math.Clamp(MaxParticles, 0, CapacityLimit) - _particles.Count);
        var count = Math.Min(requested, available);

        // Drop emission when full; do not save a backlog that would burst later.
        for (var i = 0; i < count; i++)
        {
            var localPosition = EmissionOffset + new Vector3(
                Sample(new Vector2(-0.5f, 0.5f)) * EmissionSize.X,
                0,
                Sample(new Vector2(-0.5f, 0.5f)) * EmissionSize.Y);

            _particles.Add(new Components.Particle.Particle
            {
                Position = Vector3.Transform(localPosition, owner.WorldMatrix),
                Velocity = Velocity,
                Lifetime = Math.Clamp(Sample(LifetimeRange), 0.01f, LifetimeLimit),
                InitialSize = MathF.Max(0, Sample(InitialSizeRange)),
                Amplitude = MathF.Max(0, Sample(AmplitudeRange)),
                SwaySpeed = Sample(SwaySpeedRange),
                Phase = _random.NextSingle() * MathF.Tau
            });
        }

    }

    private float Sample(Vector2 range) => range.X + (range.Y - range.X) * _random.NextSingle();

    internal float GetEmissionRate(double time)
    {
        if (EmissionRates.Length == 0) return 0;

        var phase = time / Math.Max(0.01, EmissionInterval) % EmissionRates.Length;
        var index = (int)phase;
        var current = Math.Clamp(EmissionRates[index], 0, CapacityLimit);
        var next = Math.Clamp(EmissionRates[(index + 1) % EmissionRates.Length], 0, CapacityLimit);
        return current + (next - current) * (float)(phase - index);
    }

    internal static float Evaluate(Vector2[] points, float time)
    {
        if (points.Length == 0) return 1;

        if (time <= points[0].X) return points[0].Y;

        for (var i = 1; i < points.Length; i++)
        {
            if (time > points[i].X) continue;

            var distance = points[i].X - points[i - 1].X;
            var blend = distance > 0 ? (time - points[i - 1].X) / distance : 1;
            return float.Lerp(points[i - 1].Y, points[i].Y, blend);
        }

        return points[^1].Y;
    }

    internal float GetSize(Components.Particle.Particle particle) => particle.InitialSize
                                                                     * MathF.Max(0, Evaluate(SizeOverLifetime, particle.Age / particle.Lifetime));

    internal Vector4 GetColor(Components.Particle.Particle particle)
    {
        var time = Math.Clamp(particle.Age / particle.Lifetime, 0, 1);
        var color = EvaluateColor(ColorOverLifetime, time);
        color.W *= Evaluate(AlphaOverLifetime, time);
        return Vector4.Clamp(color, Vector4.Zero, Vector4.One);
    }

    internal static Vector4 EvaluateColor(ParticleColorKey[] keys, float time)
    {
        if (keys.Length == 0) return Vector4.One;

        if (time <= keys[0].Time) return keys[0].Color;

        for (var i = 1; i < keys.Length; i++)
        {
            if (time > keys[i].Time) continue;

            var distance = keys[i].Time - keys[i - 1].Time;
            var blend = distance > 0 ? (time - keys[i - 1].Time) / distance : 1;
            return Vector4.Lerp(keys[i - 1].Color, keys[i].Color, blend);
        }

        return keys[^1].Color;
    }

    // World-space particles are drawn together after opaque geometry, without the owner's transform.
    public void Render(GameObject gameObject) { }

    public void RenderOnSelected(GameObject gameObject)
    {
        var half = EmissionSize / 2;
        var a = EmissionOffset + new Vector3(-half.X, 0, -half.Y);
        var b = EmissionOffset + new Vector3(half.X, 0, -half.Y);
        var c = EmissionOffset + new Vector3(half.X, 0, half.Y);
        var d = EmissionOffset + new Vector3(-half.X, 0, half.Y);
        Raylib.DrawLine3D(a, b, EditorTheme.ParticleEmissionOutline);
        Raylib.DrawLine3D(b, c, EditorTheme.ParticleEmissionOutline);
        Raylib.DrawLine3D(c, d, EditorTheme.ParticleEmissionOutline);
        Raylib.DrawLine3D(d, a, EditorTheme.ParticleEmissionOutline);
    }

    public void DrawOnInspector()
    {
        var target = EditorState.Selected;

        if (target == null) return;

        DrawTexturePicker();

        var offset = EmissionOffset;
        ImGui.DragFloat3("Emission offset", ref EmissionOffset, 0.1f);
        Inspector.TrackEdit(target, "Particles.Offset", offset, () => EmissionOffset, value => EmissionOffset = value);
        EditRange("Emission width / depth", () => EmissionSize, value => EmissionSize = value, 0, 100);

        var velocity = Velocity;
        ImGui.DragFloat3("Velocity (world units/s)", ref Velocity, 0.05f);
        Inspector.TrackEdit(target, "Particles.Velocity", velocity, () => Velocity, value => Velocity = value);

        EditRange("Lifetime range (s)", () => LifetimeRange, value => LifetimeRange = value, 0.01f, LifetimeLimit);
        EditRange("Initial size range", () => InitialSizeRange, value => InitialSizeRange = value, 0, 10);
        EditRange("Sway amplitude range", () => AmplitudeRange, value => AmplitudeRange = value, 0, 10);
        EditRange("Sway speed range (rad/s)", () => SwaySpeedRange, value => SwaySpeedRange = value, 0, 20);

        var limit = MaxParticles;
        ImGui.DragInt("Max particles", ref MaxParticles, 1, 0, CapacityLimit, "%d", ImGuiSliderFlags.AlwaysClamp);
        Inspector.TrackEdit(target, "Particles.Limit", limit, () => MaxParticles, value => MaxParticles = value);

        var prewarm = Prewarm;

        if (ImGui.Checkbox("Prewarm", ref prewarm))
        {
            CommandManager.Do(new ChangeValueCommand<bool>(value => Prewarm = value, Prewarm, prewarm));
        }

        if (ImGui.Button("Restart preview")) Restart();

        ImGui.SameLine();
        ImGui.TextUnformatted($"Alive: {_particles.Count}");
        ImGui.TextDisabled("World space. Restart to reapply birth settings and prewarm.");

        if (ImGui.TreeNode("Emission rate over time"))
        {
            var interval = EmissionInterval;
            ImGui.DragFloat("Seconds between values", ref EmissionInterval, 0.05f, 0.01f, 60, "%.2f", ImGuiSliderFlags.AlwaysClamp);
            Inspector.TrackEdit(target, "Particles.Interval", interval, () => EmissionInterval, value => EmissionInterval = value);

            for (var i = 0; i < EmissionRates.Length; i++)
            {
                var index = i;
                var before = EmissionRates[index];
                ImGui.DragFloat($"Rate {i + 1} (particles/s)", ref EmissionRates[index], 1, 0, CapacityLimit, "%.1f", ImGuiSliderFlags.AlwaysClamp);
                Inspector.TrackEdit(target, $"Particles.Rate.{i}", before,
                    () => EmissionRates[index], value => EmissionRates[index] = value);
            }

            if (ImGui.Button("Add rate"))
            {
                CommandManager.Do(new ChangeValueCommand<float[]>(value => EmissionRates = value,
                    EmissionRates, [.. EmissionRates, 20]));
            }

            ImGui.SameLine();

            if (ImGui.Button("Remove last rate") && EmissionRates.Length > 0)
            {
                CommandManager.Do(new ChangeValueCommand<float[]>(value => EmissionRates = value,
                    EmissionRates, EmissionRates[..^1]));
            }

            ImGui.TextWrapped("Rates blend linearly and loop. An empty list stops emission.");
            ImGui.TreePop();
        }

        EditCurve("Size over lifetime", () => SizeOverLifetime, value => SizeOverLifetime = value, 10);
        EditCurve("Alpha over lifetime", () => AlphaOverLifetime, value => AlphaOverLifetime = value, 1);

        _gradientEditor.Draw(this, target);
    }

    private void DrawTexturePicker()
    {
        ImGui.SeparatorText("Texture");
        ImGui.TextWrapped(string.IsNullOrWhiteSpace(TexturePath) ? "None (soft circle)" : TexturePath);

        if (ImGui.Button("Select Texture"))
        {
            Inspector.FinishEdit();
            _texturePicker.OpenPicker(TexturePath);
        }

        if (!string.IsNullOrWhiteSpace(TexturePath))
        {
            ImGui.SameLine();

            if (ImGui.Button("Remove Texture")) ChangeTexture("");

            if (AssetManager.Resolve(TexturePath) is not { } resolvedPath)
                ImGui.TextWrapped("Invalid texture path. Using a soft circle.");
            else if (!TextureManager.TryGet(TexturePath, out _) && TextureManager.GetError(resolvedPath) is { } error)
            {
                ImGui.TextWrapped(error);
                ImGui.TextWrapped("Using a soft circle until the texture can be loaded.");

                if (ImGui.Button("Retry texture loading")) TextureManager.Retry(resolvedPath);
            }
        }

        if (_texturePicker.DrawPicker() is { } path && path != TexturePath) ChangeTexture(path);
    }

    private void ChangeTexture(string path)
    {
        Inspector.FinishEdit();
        CommandManager.Do(new ChangeValueCommand<string>(value => TexturePath = value, TexturePath, path));
    }

    private static void EditRange(string label, Func<Vector2> get, Action<Vector2> set, float minimum, float maximum)
    {
        var before = get();
        var range = before;
        ImGui.DragFloat2(label, ref range, 0.01f, minimum, maximum, "%.3f", ImGuiSliderFlags.AlwaysClamp);
        set(range);
        Inspector.TrackEdit(EditorState.Selected!, "Particles." + label, before, get, set);
    }

    private static void EditCurve(string label, Func<Vector2[]> get, Action<Vector2[]> set, float maximum)
    {
        if (!ImGui.TreeNode(label)) return;

        var points = get();
        ImGui.TextWrapped("Time is a fraction of lifetime: 0 = birth, 1 = death. Empty curve = multiplier 1.");

        if (ImGui.BeginTable("Points", 3, ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("#", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("999").X);
            ImGui.TableSetupColumn("Lifetime fraction");
            ImGui.TableSetupColumn("Multiplier");
            ImGui.TableHeadersRow();

            for (var i = 0; i < points.Length; i++)
            {
                var index = i;
                var before = points[index];
                var time = before.X;
                var value = before.Y;
                var lower = i == 0 ? 0 : points[i - 1].X;
                var upper = i == points.Length - 1 ? 1 : points[i + 1].X;
                ImGui.PushID(i);
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted((i + 1).ToString());

                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                ImGui.SliderFloat("##LifetimeFraction", ref time, lower, upper);
                points[index].X = time;
                Inspector.TrackEdit(EditorState.Selected!, $"Particles.{label}.{i}.Time", before.X,
                    () => get()[index].X, updated => get()[index].X = updated);

                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                ImGui.DragFloat("##Multiplier", ref value, 0.01f, 0, maximum, "%.3f", ImGuiSliderFlags.AlwaysClamp);
                points[index].Y = value;
                Inspector.TrackEdit(EditorState.Selected!, $"Particles.{label}.{i}.Value", before.Y,
                    () => get()[index].Y, updated => get()[index].Y = updated);
                ImGui.PopID();
            }

            ImGui.EndTable();
        }

        if (ImGui.Button("Add point"))
        {
            CommandManager.Do(new ChangeValueCommand<Vector2[]>(set, points,
                [.. points, new Vector2(1, 1)]));
        }

        ImGui.SameLine();

        if (ImGui.Button("Remove last point") && points.Length > 0)
        {
            CommandManager.Do(new ChangeValueCommand<Vector2[]>(set, points, points[..^1]));
        }

        DrawCurvePreview(get());

        ImGui.TreePop();
    }

    private static void DrawCurvePreview(Vector2[] points)
    {
        var minimum = points.Length == 0 ? 1 : points.Min(point => point.Y);
        var maximum = points.Length == 0 ? 1 : points.Max(point => point.Y);

        if (maximum == minimum)
        {
            // A constant curve needs a nonzero axis range to remain visible.
            var padding = MathF.Max(0.1f, MathF.Abs(minimum) * 0.1f);
            minimum -= padding;
            maximum += padding;
        }

        // Four grid intervals show quarters of a particle's lifetime.
        const int intervals = 4;
        var labels = new string[intervals + 1];
        var labelWidth = 0f;

        for (var i = 0; i <= intervals; i++)
        {
            labels[i] = float.Lerp(minimum, maximum, i / (float)intervals).ToString("0.###");
            labelWidth = MathF.Max(labelWidth, ImGui.CalcTextSize(labels[i]).X);
        }

        ImGui.Spacing();
        ImGui.TextDisabled("Preview: multiplier over lifetime");
        var origin = ImGui.GetCursorScreenPos();
        var textHeight = ImGui.GetTextLineHeight();
        var spacing = ImGui.GetStyle().ItemInnerSpacing;
        var width = ImGui.GetContentRegionAvail().X;
        var plotHeight = ImGui.GetFrameHeight() * 6;
        var plotMin = origin + new Vector2(labelWidth + spacing.X, textHeight / 2);
        var plotMax = new Vector2(MathF.Max(plotMin.X + 1,
            origin.X + width - ImGui.CalcTextSize("1").X / 2), plotMin.Y + plotHeight);

        ImGui.InvisibleButton("##CurvePreview", new Vector2(MathF.Max(1, width),
            plotHeight + textHeight * 3 + spacing.Y));
        var hovered = ImGui.IsItemHovered();
        var drawList = ImGui.GetWindowDrawList();
        var textColor = ImGui.GetColorU32(ImGuiCol.TextDisabled);
        var gridColor = ImGui.GetColorU32(ImGuiCol.Border);
        var curveColor = ImGui.GetColorU32(ImGuiCol.PlotLinesHovered);
        drawList.AddRectFilled(plotMin, plotMax, ImGui.GetColorU32(ImGuiCol.FrameBg));

        Vector2 ToScreen(float time, float value) => new(
            float.Lerp(plotMin.X, plotMax.X, Math.Clamp(time, 0, 1)),
            float.Lerp(plotMax.Y, plotMin.Y, (value - minimum) / (maximum - minimum)));

        for (var i = 0; i <= intervals; i++)
        {
            var fraction = i / (float)intervals;
            var x = float.Lerp(plotMin.X, plotMax.X, fraction);
            var y = float.Lerp(plotMax.Y, plotMin.Y, fraction);
            var lifetimeLabel = fraction.ToString("0.##");
            drawList.AddLine(new Vector2(x, plotMin.Y), new Vector2(x, plotMax.Y), gridColor);
            drawList.AddLine(new Vector2(plotMin.X, y), new Vector2(plotMax.X, y), gridColor);
            drawList.AddText(new Vector2(plotMin.X - spacing.X - ImGui.CalcTextSize(labels[i]).X,
                y - textHeight / 2), textColor, labels[i]);
            drawList.AddText(new Vector2(x - ImGui.CalcTextSize(lifetimeLabel).X / 2,
                plotMax.Y + spacing.Y), textColor, lifetimeLabel);
        }

        // Use the actual knots so even short transitions remain visible.
        var previous = ToScreen(0, Evaluate(points, 0));

        foreach (var point in points)
        {
            var current = ToScreen(point.X, point.Y);
            drawList.AddLine(previous, current, curveColor, 2);
            previous = current;
        }

        drawList.AddLine(previous, ToScreen(1, Evaluate(points, 1)), curveColor, 2);

        foreach (var point in points)
        {
            drawList.AddCircleFilled(ToScreen(point.X, point.Y), 3, curveColor);
        }

        var caption = "Lifetime fraction";
        drawList.AddText(new Vector2((plotMin.X + plotMax.X - ImGui.CalcTextSize(caption).X) / 2,
            plotMax.Y + spacing.Y + textHeight), textColor, caption);

        if (hovered && ImGui.IsMouseHoveringRect(plotMin, plotMax))
        {
            var time = Math.Clamp((ImGui.GetMousePos().X - plotMin.X) / (plotMax.X - plotMin.X), 0, 1);
            ImGui.SetTooltip($"Lifetime fraction: {time:0.###}\nMultiplier: {Evaluate(points, time):0.###}");
        }

    }
}
