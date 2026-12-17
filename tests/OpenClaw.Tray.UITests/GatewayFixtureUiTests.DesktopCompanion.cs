// Proves native mascot-click typing through the real retained composer.
// Run with the fixture/keyboard opt-ins and --filter FullyQualifiedName~DesktopLobster_Click.
using System.Runtime.InteropServices;
using System.Windows.Automation;
using OpenClaw.GatewayFixtureHost;
using OpenClaw.Shared;

namespace OpenClaw.Tray.UITests;

public sealed partial class GatewayFixtureUiTests
{
    [GatewayFixtureUiFact]
    [Trait("Category", "GatewayFixture")]
    [Trait("KeyboardProof", "Required")]
    public Task DesktopLobster_ClickTypesIntoRealComposer_AfterExternalEditorFocus_AndRetainsDraft() =>
        VerifyDesktopLobsterTypingAsync(korean: false);

    [KoreanImeFact]
    [Trait("Category", "GatewayFixture")]
    [Trait("KeyboardProof", "Required")]
    public Task DesktopLobster_ComposesKoreanInRealComposer() =>
        VerifyDesktopLobsterTypingAsync(korean: true);

    private sealed class KoreanImeFactAttribute : FactAttribute
    {
        public KoreanImeFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("OPENCLAW_RUN_KOREAN_IME_PROOF") != "1")
                Skip = "Requires an interactive Windows desktop with Microsoft Korean IME in Hangul mode.";
        }
    }

    private async Task VerifyDesktopLobsterTypingAsync(bool korean)
    {
        if (Environment.GetEnvironmentVariable("OPENCLAW_RUN_KEYBOARD_PROOF") != "1")
            throw new InvalidOperationException("Explicit native keyboard proof is required.");
        // Timeout cleanup must own this process even when its UIA response blocks the body worker.
        using var other = OwnedFocusProcess.Create(editor: true);
        Assert.True(other.Start());
        void StopExternalEditor()
        {
            if (!other.HasExited) other.Kill();
        }
        try
        {
            await WithAppAsync(async run =>
            {
                await WaitForElementByIdAsync(run, "DesktopCompanionMascot", "desktop lobster");
                var saved = WithPhysicalCursorCoordinates(() =>
                {
                    Assert.True(GetCursorPos(out var point));
                    return point;
                });
                var restoreImeMode = false;
                try
                {
                    AutomationElement? external = null;
                    await WaitUiAsync(run, () =>
                    {
                        Assert.False(other.HasExited, "The owned external editor exited before readiness.");
                        other.Refresh();
                        if (other.MainWindowHandle == IntPtr.Zero) return false;
                        external = AutomationElement.FromHandle(other.MainWindowHandle).FindFirst(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.AutomationIdProperty, "OwnedFocusControl"));
                        return external is { Current.IsOffscreen: false, Current.IsEnabled: true };
                    }, "owned external textbox");
                    var externalEditor = external!;
                    int[]? editorIdentity = null;
                    var expected = "";
                    foreach (var text in korean ? new[] { "한 " } : new[] { "lobster", " again" })
                    {
                        await ClickFocusTargetWithoutActivationAsync(run, externalEditor, other.Id);
                        await WaitUiAsync(run, () => ForegroundBelongsTo(other.Id) &&
                            externalEditor.Current.HasKeyboardFocus, "external textbox owns native input");
                        if (korean)
                        {
                            var control = (ValuePattern)externalEditor.GetCurrentPattern(ValuePattern.Pattern);
                            var externalForeground = OwnedForeground(other.Id);
                            TypeKoreanWord(externalForeground);
                            try
                            {
                                await WaitUiAsync(run, () => control.Current.Value is "한 " or "gks ",
                                    "the external editor receives the test keys", TimeSpan.FromSeconds(5));
                                if (control.Current.Value == "gks ")
                                {
                                    control.SetValue("");
                                    ToggleKoreanMode(externalForeground);
                                    restoreImeMode = true;
                                    TypeKoreanWord(externalForeground);
                                }
                                await WaitUiAsync(run, () => control.Current.Value == text,
                                    "the same Korean IME keystrokes compose in the external editor", TimeSpan.FromSeconds(5));
                            }
                            catch (TimeoutException)
                            {
                                output.WriteLine($"External synthetic draft: '{control.Current.Value}'");
                                throw;
                            }
                            control.SetValue("");
                        }
                        var mascot = await WaitForElementByIdAsync(run, "DesktopCompanionMascot", "clickable lobster");
                        // Do not activate the app or focus the editor on behalf of the production click path.
                        await ClickFocusTargetWithoutActivationAsync(run, mascot, run.AppProcessId);
                        AutomationElement? input = null;
                        AutomationElement? popup = null;
                        await WaitUiAsync(run, () =>
                        {
                            popup = AppWindows(run).FirstOrDefault(window => window.FindFirst(TreeScope.Descendants,
                                new PropertyCondition(AutomationElement.AutomationIdProperty, "DesktopCompanionDismiss"))
                                is { Current.IsOffscreen: false });
                            input = popup?.FindFirst(TreeScope.Descendants,
                                new PropertyCondition(AutomationElement.AutomationIdProperty, "ChatComposerInput"));
                            return input is { Current.IsOffscreen: false, Current.IsEnabled: true, Current.HasKeyboardFocus: true }
                                && ForegroundBelongsTo(run.AppProcessId);
                        }, "real lobster composer owns input after clicking only the mascot");
                        var editor = input!;
                        var bubble = popup!;
                        if (editorIdentity is null) editorIdentity = editor.GetRuntimeId();
                        else Assert.Equal(editorIdentity, editor.GetRuntimeId());
                        Assert.Equal(expected, ((ValuePattern)editor.GetCurrentPattern(ValuePattern.Pattern)).Current.Value);
                        var foreground = OwnedForeground(run.AppProcessId);
                        string SyntheticDraft() => ((ValuePattern)editor.GetCurrentPattern(ValuePattern.Pattern)).Current.Value;
                        if (korean)
                        {
                            TypeKoreanWord(foreground);
                            await WaitUiAsync(run, () => SyntheticDraft() is "한 " or "gks ",
                                "the mascot composer receives the test keys", TimeSpan.FromSeconds(5));
                            if (SyntheticDraft() == "gks ")
                            {
                                ((ValuePattern)editor.GetCurrentPattern(ValuePattern.Pattern)).SetValue("");
                                ToggleKoreanMode(foreground);
                                TypeKoreanWord(foreground);
                            }
                        }
                        else NativeKeyboardProof.TypeText(foreground, text);
                        expected += text;
                        try
                        {
                            await WaitUiAsync(run, () => SyntheticDraft() == expected,
                                "native keystrokes in the retained production composer");
                        }
                        catch (TimeoutException)
                        {
                            output.WriteLine($"Synthetic draft: '{SyntheticDraft()}'");
                            throw;
                        }
                        Assert.Empty(((ValuePattern)externalEditor.GetCurrentPattern(ValuePattern.Pattern)).Current.Value);
                        if (text == "lobster")
                        {
                            var dismiss = bubble.FindFirst(TreeScope.Descendants,
                                new PropertyCondition(AutomationElement.AutomationIdProperty, "DesktopCompanionDismiss"));
                            Assert.NotNull(dismiss);
                            Invoke(dismiss);
                            await WaitUiAsync(run, () => editor.Current.IsOffscreen, "lobster chat dismissed with draft retained");
                        }
                    }
                }
                finally
                {
                    try
                    {
                        var foreground = GetForegroundWindow();
                        GetWindowThreadProcessId(foreground, out var process);
                        if (restoreImeMode && (process == run.AppProcessId || process == other.Id))
                            ToggleKoreanMode(foreground);
                    }
                    finally
                    {
                        WithPhysicalCursorCoordinates(() =>
                        {
                            Assert.True(SetCursorPos(saved.X, saved.Y));
                            return true;
                        });
                    }
                }
            }, allowSessionMutations: true, configureProfile: profile =>
            {
                var path = Path.Combine(profile.DataDirectory, "settings.json");
                var settings = SettingsData.FromJson(File.ReadAllText(path));
                Assert.NotNull(settings);
                settings.ShowDesktopCompanion = true;
                settings.DesktopCompanionOnlyWhenMinimized = false;
                File.WriteAllText(path, settings.ToJson());
            }, releasePendingResponses: StopExternalEditor);
        }
        finally
        {
            StopExternalEditor();
            await other.WaitForExitAsync().WaitAsync(TestSupport.RenderedConditionTimeout);
        }
    }

    private static nint OwnedForeground(int processId)
    {
        var foreground = GetForegroundWindow();
        GetWindowThreadProcessId(foreground, out var foregroundProcess);
        Assert.Equal((uint)processId, foregroundProcess);
        return foreground;
    }

    private static void TypeKoreanWord(nint foreground)
    {
        var inputThread = GetWindowThreadProcessId(foreground, out _);
        Assert.Equal(0x0412, (int)GetKeyboardLayout(inputThread) & 0xffff);
        // G K S Space are ㅎ ㅏ ㄴ and a composition delimiter on Korean two-set.
        NativeKeyboardProof.PressScanCodes(foreground, extended: false, 0x22, 0x25, 0x1f, 0x39);
    }

    private static void ToggleKoreanMode(nint foreground) =>
        NativeKeyboardProof.PressScanCodes(foreground, extended: true, 0x38);

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint threadId);

    private static async Task ClickFocusTargetWithoutActivationAsync(
        GatewayFixtureRun run, AutomationElement target, int processId)
    {
        System.Windows.Rect? previous = null;
        FixturePoint point = default;
        await WaitUiAsync(run, () => WithPhysicalCursorCoordinates(() =>
        {
            var bounds = target.Current.BoundingRectangle;
            var stable = previous == bounds;
            previous = bounds;
            if (!stable || target.Current.IsOffscreen || !target.Current.IsEnabled || bounds.Width <= 0 || bounds.Height <= 0)
                return false;
            point = new() { X = (int)(bounds.Left + bounds.Width / 2), Y = (int)(bounds.Top + bounds.Height / 2) };
            GetWindowThreadProcessId(WindowFromPoint(point), out var owner);
            if (owner == 0) return false;
            Assert.Equal((uint)processId, owner);
            Assert.True(SetCursorPos(point.X, point.Y));
            return true;
        }), "stable owned click target");
        await WaitUiAsync(run, () => WithPhysicalCursorCoordinates(() =>
            GetCursorPos(out var current) && current.Equals(point)), "cursor reaches owned click target");
        WithPhysicalCursorCoordinates(() =>
        {
            Assert.True(GetCursorPos(out var current));
            Assert.Equal(point, current);
            Assert.True(target.Current.BoundingRectangle.Contains(new System.Windows.Point(point.X, point.Y)));
            GetWindowThreadProcessId(WindowFromPoint(current), out var owner);
            Assert.Equal((uint)processId, owner);
            var inputs = new[]
            {
                new FixtureInput { Mouse = new FixtureMouse { Flags = 2 } },
                new FixtureInput { Mouse = new FixtureMouse { Flags = 4 } },
            };
            var sent = SendInput(2, inputs, Marshal.SizeOf<FixtureInput>());
            if (sent == 1) SendInput(1, [inputs[1]], Marshal.SizeOf<FixtureInput>());
            Assert.Equal(2u, sent);
            return true;
        });
    }
}
