using AlpacaEngine.Editor;

namespace AlpacaEngine.Managers;

internal static class AssetManager
{
    internal static string? Resolve(string path)
    {
        try
        {
            return Path.GetFullPath(path,
                Path.GetFullPath(EditorState.WorkingDirectory ?? Directory.GetCurrentDirectory()));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
