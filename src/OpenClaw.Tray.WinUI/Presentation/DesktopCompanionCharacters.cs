using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenClawTray.Presentation;

/// <summary>Discovers preconverted local artwork, for example Assets/Characters/aethercore.</summary>
internal sealed record DesktopCompanionCharacter(string Id, string DisplayName, string Folder)
{
    public IReadOnlyList<string> GetFrames(string state) => Enumerable.Range(0, 8)
        .Select(index => Path.Combine(Folder, $"{state}-{index}.png"))
        .TakeWhile(IsLocalFile)
        .ToArray();

    private static bool IsLocalFile(string path)
    {
        var file = new FileInfo(path);
        return file.Exists && file.Length is > 0 and <= 2_000_000 &&
            (file.Attributes & FileAttributes.ReparsePoint) == 0;
    }
}

internal static partial class DesktopCompanionCharacters
{
    public static IReadOnlyList<DesktopCompanionCharacter> Discover() => Discover(
        Path.Combine(AppContext.BaseDirectory, "Assets", "Characters"));

    internal static IReadOnlyList<DesktopCompanionCharacter> Discover(string root)
    {
        var result = new List<DesktopCompanionCharacter>();
        try
        {
            if (Directory.Exists(root) && (File.GetAttributes(root) & FileAttributes.ReparsePoint) == 0)
            {
                foreach (var directory in Directory.EnumerateDirectories(root))
                {
                    var character = Read(directory);
                    if (character is not null) result.Add(character);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The original appearance remains available.
        }
        return result.OrderBy(item => item.DisplayName, StringComparer.CurrentCulture).ToArray();
    }

    private static DesktopCompanionCharacter? Read(string directory)
    {
        try
        {
            var id = Path.GetFileName(directory);
            if (!CharacterId().IsMatch(id) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                return null;
            var manifest = new FileInfo(Path.Combine(directory, "pet.json"));
            if (!manifest.Exists || manifest.Length is <= 0 or > 16384 ||
                (manifest.Attributes & FileAttributes.ReparsePoint) != 0)
                return null;
            using var stream = manifest.OpenRead();
            using var json = JsonDocument.Parse(stream);
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("id", out var manifestId) ||
                manifestId.ValueKind != JsonValueKind.String || manifestId.GetString() != id ||
                !json.RootElement.TryGetProperty("displayName", out var displayName) ||
                displayName.ValueKind != JsonValueKind.String ||
                displayName.GetString()?.Trim() is not { Length: > 0 and <= 80 } label ||
                label.Any(char.IsControl))
                return null;
            var character = new DesktopCompanionCharacter(id, label, directory);
            return character.GetFrames("idle").Count > 0 ? character : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{0,47}$", RegexOptions.CultureInvariant)]
    private static partial Regex CharacterId();
}
