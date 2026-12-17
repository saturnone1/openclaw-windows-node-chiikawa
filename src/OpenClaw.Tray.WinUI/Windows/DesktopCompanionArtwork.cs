using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using OpenClaw.SetupEngine;
using OpenClaw.SetupEngine.UI.Controls;
using OpenClawTray.Presentation;
using Windows.UI.ViewManagement;

namespace OpenClawTray.Windows;

/// <summary>Displays local sprite frames inside the existing desktop companion hit target.</summary>
internal sealed class DesktopCompanionArtwork : Grid
{
    private readonly OnboardingMascot _builtin = new();
    private readonly Image _sprite = new() { Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(125) };
    private readonly UISettings _accessibility = new();
    private readonly Dictionary<string, BitmapImage> _images = new(StringComparer.Ordinal);
    private DesktopCompanionCharacter? _character;
    private IReadOnlyList<string> _frames = [];
    private string? _id;
    private long _revision = -1;
    private int _index;

    public DesktopCompanionArtwork()
    {
        Children.Add(_builtin);
        Children.Add(_sprite);
        Loaded += (_, _) => Resume();
        Unloaded += (_, _) => Stop();
        _timer.Tick += (_, _) =>
        {
            if (_frames.Count < 2 || !_accessibility.AnimationsEnabled)
            {
                _timer.Stop();
                return;
            }
            ShowFrame((_index + 1) % _frames.Count);
        };
        _sprite.ImageFailed += (_, _) => UseBuiltin();
    }

    public void Present(string id, OnboardingMascotMood mood, long revision, double size)
    {
        Width = Height = _builtin.Width = _builtin.Height = size;
        if (_id != id)
        {
            _id = id;
            _revision = -1;
            _images.Clear();
            _character = id.Length == 0 ? null : DesktopCompanionCharacters.Discover()
                .FirstOrDefault(character => character.Id == id);
        }
        if (_revision == revision) return;
        _revision = revision;

        if (_character is { } character)
        {
            var state = mood switch
            {
                OnboardingMascotMood.Happy => "happy",
                OnboardingMascotMood.Sad => "failed",
                OnboardingMascotMood.Attentive => "waiting",
                _ => "idle",
            };
            _frames = character.GetFrames(state);
            if (_frames.Count == 0) _frames = character.GetFrames("idle");
            if (_frames.Count > 0)
            {
                _builtin.IsAnimationEnabled = false;
                _builtin.Visibility = Visibility.Collapsed;
                _sprite.Visibility = Visibility.Visible;
                ShowFrame(0);
                Resume();
                return;
            }
        }

        UseBuiltin();
        _builtin.Mood = OnboardingMascotMood.Idle;
        _builtin.Mood = mood;
    }

    public void Stop()
    {
        _timer.Stop();
        _builtin.IsAnimationEnabled = false;
    }

    public void WakeUp()
    {
        if (_sprite.Visibility != Visibility.Visible) _builtin.WakeUp();
    }

    private void Resume()
    {
        if (!IsLoaded) return;
        if (_sprite.Visibility == Visibility.Visible)
        {
            if (_frames.Count > 1 && _accessibility.AnimationsEnabled) _timer.Start();
        }
        else
            _builtin.IsAnimationEnabled = true;
    }

    private void ShowFrame(int index)
    {
        _index = index;
        var path = _frames[index];
        if (!_images.TryGetValue(path, out var image))
        {
            image = new BitmapImage(new Uri(path, UriKind.Absolute));
            _images.Add(path, image);
        }
        _sprite.Source = image;
    }

    private void UseBuiltin()
    {
        _timer.Stop();
        _frames = [];
        _sprite.Visibility = Visibility.Collapsed;
        _sprite.Source = null;
        _builtin.Visibility = Visibility.Visible;
        Resume();
    }
}
