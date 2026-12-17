using System.Text.Json;

namespace OpenClawTray.Theming;

internal static class CompanionWebChatPalette
{
    private const string Styles = """
        @media (forced-colors: none) {
            html:root[data-theme-mode="light"], html:root[data-theme="light"]:not([data-theme-mode]) {
                --bg: #fffdf7;
                --bg-content: #fffdf7;
                --bg-accent: #f8efe1;
                --bg-hover: #e3f1da;
                --bg-elevated: #fff3d2;
                --panel: #fffaf0;
                --card: #fffaf0;
                --text: #493a34;
                --text-strong: #332720;
                --muted: #715c52;
                --border: #c8b7a9;
                --accent: #923a57;
            }
            html:root[data-theme-mode="dark"], html:root[data-theme="dark"]:not([data-theme-mode]) {
                --bg: #302824;
                --bg-content: #302824;
                --bg-accent: #392e28;
                --bg-hover: #3e4c37;
                --bg-elevated: #483925;
                --panel: #362d27;
                --card: #362d27;
                --text: #fff3e7;
                --text-strong: #fff8f0;
                --muted: #d2bbad;
                --border: #806c60;
                --accent: #ffbbce;
            }
        }
        """;

    /// <summary>Colors the existing Gateway chat document without reading or persisting its URL parameters.</summary>
    public static string? ScriptFor(string? chatUrl)
    {
        if (!Uri.TryCreate(chatUrl, UriKind.Absolute, out var target) ||
            target.Scheme is not ("http" or "https") ||
            target.UserInfo.Length != 0 ||
            target.AbsolutePath.TrimEnd('/') != "/chat")
            return null;

        var origin = JsonSerializer.Serialize(target.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped));
        var styles = JsonSerializer.Serialize(Styles);
        return $$"""
            (() => {
                if (window.location.origin !== {{origin}} ||
                    (window.location.pathname !== '/chat' && window.location.pathname !== '/chat/') ||
                    !document.head) return;
                const id = 'companion-chiikawa-palette';
                if (document.getElementById(id)) return;
                const style = document.createElement('style');
                style.id = id;
                style.textContent = {{styles}};
                document.head.appendChild(style);
            })();
            """;
    }
}
