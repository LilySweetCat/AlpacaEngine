using System.Collections.Frozen;
using AlpacaEngine.Editor;
using AlpacaEngine.Logging;
using Raylib_cs;

namespace AlpacaEngine.Managers;

// Owns override textures. Imported textures remain owned by the cached model.
public static class TextureManager
{
    public static IReadOnlySet<string> SupportedExtensions { get; } = new[]
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".tga", ".gif"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, Texture2D> Textures = new(EditorState.PathComparer);
    private static readonly Dictionary<string, string> Errors = new(EditorState.PathComparer);

    public static string? GetError(string path) => Errors.GetValueOrDefault(path);

    public static void Retry(string path)
    {
        Logger.Write(LogLevel.Info, $"User requested texture loading retry: {path}");
        Errors.Remove(path);
    }

    public static bool TryGet(string path, out Texture2D texture)
    {
        texture = default;

        if (AssetManager.Resolve(path) is not { } resolvedPath) return false;

        if (Textures.TryGetValue(resolvedPath, out texture)) return true;

        if (Errors.ContainsKey(resolvedPath)) return false;

        if (!File.Exists(resolvedPath))
        {
            Errors[resolvedPath] = "Texture file not found: " + resolvedPath;
            Logger.Write(LogLevel.Error, Errors[resolvedPath]);
            return false;
        }

        if (!Raylib.IsWindowReady()) return false;

        texture = Raylib.LoadTexture(resolvedPath);

        if (!Raylib.IsTextureValid(texture))
        {
            if (texture.Id != 0) Raylib.UnloadTexture(texture);

            texture = default;
            Errors[resolvedPath] = "Could not load texture: " + resolvedPath;
            Logger.Write(LogLevel.Error, Errors[resolvedPath]);
            return false;
        }

        Textures.Add(resolvedPath, texture);
        Logger.Write(LogLevel.Info, $"Texture loaded: {resolvedPath}");
        return true;
    }

    public static void UnloadAll()
    {
        foreach (var texture in Textures.Values) Raylib.UnloadTexture(texture);

        Textures.Clear();
        Errors.Clear();
    }
}
