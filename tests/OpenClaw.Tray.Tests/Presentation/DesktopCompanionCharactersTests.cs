using OpenClawTray.Presentation;
using Xunit;

namespace OpenClaw.Tray.Tests.Presentation;

public sealed class DesktopCompanionCharactersTests
{
    [Fact]
    public void DiscoveryRequiresLocalIdleArtwork()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var bundled = Path.Combine(root.FullName, "bundled");
            WritePack(bundled, "sample", "Bundled name");
            WritePack(bundled, "extra", "Extra character");
            WritePack(bundled, "missing", "Missing frames", writeIdle: false);
            var entries = DesktopCompanionCharacters.Discover(bundled);
            Assert.Equal(["sample", "extra"], entries.Select(item => item.Id).ToArray());
            var pack = entries[0];
            Assert.Equal("Bundled name", pack.DisplayName);
            Assert.Single(pack.GetFrames("idle"));
            Assert.Empty(pack.GetFrames("happy"));
            File.Delete(pack.GetFrames("idle")[0]);
            Assert.Equal("extra", Assert.Single(DesktopCompanionCharacters.Discover(bundled)).Id);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static void WritePack(string root, string id, string name, bool writeIdle = true)
    {
        var directory = Directory.CreateDirectory(Path.Combine(root, id)).FullName;
        File.WriteAllText(Path.Combine(directory, "pet.json"),
            System.Text.Json.JsonSerializer.Serialize(new { id, displayName = name }));
        if (writeIdle) File.WriteAllBytes(Path.Combine(directory, "idle-0.png"), [1]);
    }
}
