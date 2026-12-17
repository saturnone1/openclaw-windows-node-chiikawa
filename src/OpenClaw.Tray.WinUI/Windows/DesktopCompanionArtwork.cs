using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Input;
using OpenClaw.SetupEngine;
using OpenClaw.SetupEngine.UI.Controls;
using OpenClawTray.Presentation;
using OpenClawTray.Services;
using Windows.Graphics.Imaging;
using Windows.UI.ViewManagement;

namespace OpenClawTray.Windows;

/// <summary>Displays local sprite frames inside the existing desktop companion hit target.</summary>
internal sealed class DesktopCompanionArtwork : Grid
{
    private const int FrameWidth = 192;
    private const int FrameHeight = 208;
    private static readonly string[] MotionNames =
        ["idle", "waving", "jumping", "running-right", "running-left", "running", "review", "waiting", "failed", "look"];
    private readonly OnboardingMascot _builtin = new();
    private readonly Image _sprite = new() { Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer _timer = new();
    private readonly UISettings _accessibility = new();
    private readonly Dictionary<string, IReadOnlyList<DesktopCompanionFrame>> _clips = new(StringComparer.Ordinal);
    private WriteableBitmap? _bitmap;
    private IReadOnlyDictionary<string, byte[]>? _pixels;
    private CancellationTokenSource? _preload;
    private DesktopCompanionCharacter? _character;
    private IReadOnlyList<DesktopCompanionFrame> _frames = [];
    private AppNotification? _notification;
    private string? _id;
    private string _restingMotion = "idle";
    private string? _gesture, _dragMotion, _playing;
    private int? _look, _dragX;
    private bool _hostVisible = true;
    private long _revision = -1;
    private int _index;

    public DesktopCompanionArtwork()
    {
        Children.Add(_builtin);
        Children.Add(_sprite);
        Loaded += (_, _) =>
        {
            _accessibility.AnimationsEnabledChanged += OnAnimationsChanged;
            PrepareFrames();
            RefreshMotion();
            Resume();
        };
        Unloaded += (_, _) =>
        {
            _accessibility.AnimationsEnabledChanged -= OnAnimationsChanged;
            CancelPreload();
            Stop();
        };
        PointerMoved += OnPointerMoved;
        PointerExited += (_, _) => { _look = null; RefreshMotion(); };
        _timer.Tick += (_, _) => Advance();
    }

    public void Present(string id, OnboardingMascotMood mood, long revision, double size,
        string activity, AppNotification? notification)
    {
        Width = Height = _builtin.Width = _builtin.Height = size;
        var selected = _id != id;
        if (selected)
        {
            _timer.Stop();
            CancelPreload();
            _id = id;
            _revision = -1;
            _playing = _gesture = _dragMotion = null;
            _look = _dragX = null;
            _pixels = null;
            _frames = [];
            _clips.Clear();
            _character = id.Length == 0 ? null : DesktopCompanionCharacters.Discover()
                .FirstOrDefault(character => character.Id == id);
        }
        if (_character is not null)
        {
            var resting = notification?.Severity switch
            {
                AppNotificationSeverity.Error => "failed",
                AppNotificationSeverity.Warning => "waiting",
                _ => activity,
            };
            if (resting != _restingMotion && resting != "idle" && _gesture == "waving") _gesture = null;
            _restingMotion = resting;
            var newNotification = !ReferenceEquals(_notification, notification);
            _notification = notification;
            if (selected || newNotification && notification is not null && resting == "idle")
                _gesture = resting == "idle" && CanAnimate ? "waving" : null;
            PrepareFrames();
            if (RefreshMotion()) return;
        }

        if (_revision == revision) return;
        _revision = revision;
        UseBuiltin();
        _builtin.Mood = OnboardingMascotMood.Idle;
        _builtin.Mood = mood;
    }

    public void Stop()
    {
        _timer.Stop();
        _builtin.IsAnimationEnabled = false;
    }

    public void SetHostVisible(bool visible)
    {
        if (_hostVisible == visible) return;
        _hostVisible = visible;
        if (!visible)
        {
            _gesture = _dragMotion = null;
            _look = _dragX = null;
            _timer.Stop();
        }
        else if (_character is not null && _restingMotion == "idle" && CanAnimate)
            _gesture = "waving";
        RefreshMotion();
    }

    public void ReactToClick()
    {
        if (_character is null || !CanAnimate) return;
        _gesture = "jumping";
        RefreshMotion(restart: true);
    }

    public void MoveForDrag(int displacementX)
    {
        if (_character is null)
        {
            _builtin.WakeUp();
            return;
        }
        if (displacementX != (_dragX ?? 0))
            _dragMotion = displacementX < (_dragX ?? 0) ? "running-left" : "running-right";
        _dragX = displacementX;
        _gesture = null;
        RefreshMotion();
    }

    public void EndDrag()
    {
        _dragX = null;
        _dragMotion = null;
        RefreshMotion();
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(this).Position;
        SetGaze(point.X - ActualWidth / 2, point.Y - ActualHeight / 2);
    }

    internal void SetGaze(double x, double y)
    {
        if (_character is null || !CanAnimate) return;
        _look = Direction(x, y);
        RefreshMotion();
    }

    internal static int? Direction(double x, double y)
    {
        if (x * x + y * y < 16) return null;
        var angle = Math.Atan2(x, -y); // Up is zero; angles advance clockwise.
        return ((int)Math.Round(angle * 8 / Math.PI) + 16) % 16;
    }

    private void OnAnimationsChanged(UISettings sender, object args) =>
        DispatcherQueue.TryEnqueue(() => RefreshMotion(restart: true));

    private bool CanAnimate => _hostVisible && _accessibility.AnimationsEnabled;

    private IReadOnlyList<DesktopCompanionFrame> FramesFor(string motion)
    {
        if (!_clips.TryGetValue(motion, out var frames))
        {
            frames = _character!.GetClip(motion);
            _clips.Add(motion, frames);
        }
        return frames;
    }

    private bool RefreshMotion(bool restart = false)
    {
        if (_character is null) return false;
        if (!CanAnimate)
        {
            _gesture = null;
            _look = null;
        }
        // Keep the last composed image while a newly selected character is being decoded.
        if (_pixels is null) return true;
        if (_gesture is { } requested && FramesFor(requested).Count == 0) _gesture = null;
        var gesture = CanAnimate ? _gesture : null;
        var look = CanAnimate && _restingMotion == "idle" && _dragMotion is null && gesture is null ? _look : null;
        var motion = (CanAnimate ? _dragMotion : null) ?? gesture ?? (look.HasValue ? "look" : _restingMotion);
        var frames = FramesFor(motion);
        if (frames.Count == 0)
        {
            motion = _restingMotion;
            frames = FramesFor(motion);
        }
        if (frames.Count == 0)
        {
            motion = "idle";
            frames = FramesFor(motion);
        }
        if (frames.Count == 0) return false;

        var index = motion == "look" ? Math.Min(look.GetValueOrDefault(), frames.Count - 1) : 0;
        if (!restart && _playing == motion && (motion != "look" || _index == index)) return true;

        _timer.Stop();
        _playing = motion;
        _frames = frames;
        ShowFrame(index);
        return true;
    }

    private void Advance()
    {
        _timer.Stop();
        if (!CanAnimate || _frames.Count == 0 || _playing == "look") return;
        var next = _index + 1;
        if (next == _frames.Count && _playing == _gesture)
        {
            _gesture = null;
            RefreshMotion(restart: true);
        }
        else
            ShowFrame(next % _frames.Count);
    }

    private void Resume()
    {
        if (!IsLoaded) return;
        if (_sprite.Visibility == Visibility.Visible)
        {
            if (!_timer.IsEnabled && _playing != "look" && CanAnimate &&
                (_frames.Count > 1 || _frames.Count == 1 && _playing == _gesture) &&
                _pixels is not null)
            {
                _timer.Interval = TimeSpan.FromMilliseconds(_frames[_index].HoldMilliseconds);
                _timer.Start();
            }
        }
        else
            _builtin.IsAnimationEnabled = true;
    }

    private void ShowFrame(int index)
    {
        _index = index;
        var path = _frames[index].Path;
        var bitmap = _bitmap ??= new WriteableBitmap(FrameWidth, FrameHeight);
        using var buffer = bitmap.PixelBuffer.AsStream();
        buffer.Write(_pixels![path]);
        bitmap.Invalidate();
        if (_sprite.Source is null) _sprite.Source = bitmap;
        _sprite.Visibility = Visibility.Visible;
        _builtin.IsAnimationEnabled = false;
        _builtin.Visibility = Visibility.Collapsed;
        Resume();
    }

    private void PrepareFrames()
    {
        if (!IsLoaded || _character is null || _pixels is not null || _preload is not null) return;
        var paths = MotionNames.SelectMany(FramesFor).Select(frame => frame.Path).Distinct(StringComparer.Ordinal).ToArray();
        _preload = new CancellationTokenSource();
        _ = PrepareFramesAsync(paths, _preload);
    }

    private void CancelPreload()
    {
        var pending = _preload;
        _preload = null;
        pending?.Cancel();
    }

    private async Task PrepareFramesAsync(string[] paths, CancellationTokenSource operation)
    {
        try
        {
            var pixels = await Task.Run(() => DecodeFramesAsync(paths, operation.Token), operation.Token);
            if (!ReferenceEquals(_preload, operation)) return;
            _pixels = pixels;
            if (!RefreshMotion()) UseBuiltin();
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException or ArgumentException)
        {
            if (!ReferenceEquals(_preload, operation)) return;
            Logger.Warn($"Desktop character frame preparation failed ({error.GetType().Name}, 0x{error.HResult:X8}).");
            _character = null;
            UseBuiltin();
        }
        finally
        {
            if (ReferenceEquals(_preload, operation)) _preload = null;
            operation.Dispose();
        }
    }

    private static async Task<Dictionary<string, byte[]>> DecodeFramesAsync(string[] paths, CancellationToken ct)
    {
        var frames = new Dictionary<string, byte[]>(paths.Length, StringComparer.Ordinal);
        foreach (var path in paths)
        {
            ct.ThrowIfCancellationRequested();
            using var stream = File.OpenRead(path).AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(ct);
            if (decoder.PixelWidth != FrameWidth || decoder.PixelHeight != FrameHeight || decoder.FrameCount != 1)
                throw new IOException("Unexpected desktop character frame size or format.");
            var pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(ct);
            var bytes = pixels.DetachPixelData();
            if (bytes.Length != FrameWidth * FrameHeight * 4)
                throw new IOException("Incomplete desktop character frame.");
            frames.Add(path, bytes);
        }
        return frames;
    }

    private void UseBuiltin()
    {
        _timer.Stop();
        _playing = null;
        _frames = [];
        _sprite.Visibility = Visibility.Collapsed;
        _builtin.Visibility = Visibility.Visible;
        Resume();
    }
}
