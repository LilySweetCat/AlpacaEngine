using System.Numerics;

namespace AlpacaEngine.Rendering;

// Immutable settings are safe to retain in Undo history and duplicated components.
public sealed record MaterialOverride
{
    // Null inherits the imported color. Channels use normalized RGBA (0..1).
    public Vector4? BaseColor { get; init; }

    // Null inherits the imported texture; an empty string explicitly removes it.
    public string? AlbedoTexturePath { get; init; }
}
