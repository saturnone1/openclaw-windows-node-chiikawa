using OpenClawTray.Theming;

namespace OpenClaw.Tray.Tests;

public class CompanionWebChatPaletteTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("file:///chat")]
    [InlineData("https://gateway.example.test/settings")]
    [InlineData("https://gateway.example.test/chat/other")]
    [InlineData("https://user@gateway.example.test/chat")]
    public void DoesNotCreateAScriptOutsideGatewayChat(string? url)
    {
        Assert.Null(CompanionWebChatPalette.ScriptFor(url));
    }

    [Theory]
    [InlineData("https://gateway.example.test/chat?token=test-secret&session=test-session", "https://gateway.example.test")]
    [InlineData("http://localhost:18789/chat/", "http://localhost:18789")]
    public void CreatesAnOriginBoundPaletteWithoutQueryOrNavigationChanges(string url, string origin)
    {
        var script = Assert.IsType<string>(CompanionWebChatPalette.ScriptFor(url));

        Assert.Contains($"window.location.origin !== \"{origin}\"", script);
        Assert.Contains("window.location.pathname", script);
        Assert.Contains("forced-colors: none", script);
        Assert.Contains("companion-chiikawa-palette", script);
        Assert.DoesNotContain("test-secret", script);
        Assert.DoesNotContain("test-session", script);
        Assert.DoesNotContain("localStorage", script);
        Assert.DoesNotContain("display:", script);
    }
}
