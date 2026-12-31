using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Sofaside.App.Controls;

/// <summary>
/// Plays a video stream. WPF's own player can't read streams, so this borrows the browser that comes with Windows.
/// The browser only runs while this control is on screen.
/// </summary>
internal sealed class TrailerPlayer : Decorator
{
    public static readonly DependencyProperty AddressProperty = DependencyProperty.Register(
        nameof(Address), typeof(string), typeof(TrailerPlayer), new PropertyMetadata(null, OnAddressChanged));

    public static readonly DependencyProperty FolderProperty = DependencyProperty.Register(
        nameof(Folder), typeof(string), typeof(TrailerPlayer));

    public static readonly DependencyProperty CloseCommandProperty = DependencyProperty.Register(
        nameof(CloseCommand), typeof(ICommand), typeof(TrailerPlayer));

    /// <summary>Only the video may load, and nothing in the page can reach anything else.</summary>
    private const string Page = """
        <!DOCTYPE html>
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; media-src https: blob:;
              script-src 'unsafe-inline'; style-src 'unsafe-inline'">
        <style>
          html, body { margin: 0; height: 100%; background: #08080A; overflow: hidden }
          video { width: 100%; height: 100%; outline: none }
        </style>
        <video controls autoplay disablepictureinpicture
               controlslist="nodownload noremoteplayback"></video>
        <script>
          const video = document.querySelector('video');
          const tell = message => chrome.webview.postMessage(message);
          video.volume = 0.6;
          video.onerror = () => tell('failed');
          // The browser is a window of its own, so Sofaside never sees what is pressed inside it.
          let leftFullScreen = 0;
          document.onfullscreenchange = () => leftFullScreen = document.fullscreenElement ? Infinity : Date.now();
          addEventListener('keydown', e => {
            if (e.key === 'f') document.fullscreenElement ? document.exitFullscreen() : video.requestFullscreen();
            // The Escape that leaves full screen shouldn't close the player as well.
            const isLeaving = Date.now() - leftFullScreen < 300;
            if ((e.key === 'Escape' || e.key === 'Backspace') && !isLeaving) tell('close');
          });
          video.src = ADDRESS;
        </script>
        """;

    private WebView2? _browser;
    private Window? _fullScreen;

    public TrailerPlayer()
    {
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }

    public string? Address
    {
        get => (string?)GetValue(AddressProperty);
        set => SetValue(AddressProperty, value);
    }

    /// <summary>Where the browser keeps its own files.</summary>
    public string? Folder
    {
        get => (string?)GetValue(FolderProperty);
        set => SetValue(FolderProperty, value);
    }

    /// <summary>Escape closes the player, also when the browser has the keyboard.</summary>
    public ICommand? CloseCommand
    {
        get => (ICommand?)GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    /// <summary>
    /// The browser gets the shape of a trailer and no more, so everything around it belongs to the window and a press
    /// there closes the player.
    /// </summary>
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var width = Math.Min(arrangeSize.Width, arrangeSize.Height * 16 / 9);
        var size = new Size(width, width * 9 / 16);
        var corner = new Point((arrangeSize.Width - size.Width) / 2, (arrangeSize.Height - size.Height) / 2);
        Child?.Arrange(new Rect(corner, size));
        return arrangeSize;
    }

    private static void OnAddressChanged(DependencyObject element, DependencyPropertyChangedEventArgs e) =>
        ((TrailerPlayer)element).Play();

    private async void Start()
    {
        var browser = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.Black };
        _browser = browser;
        Child = browser;
        try
        {
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var environment = await CoreWebView2Environment.CreateAsync(null, Folder, options);
            await browser.EnsureCoreWebView2Async(environment);
        }
        catch (Exception problem) when (problem is WebView2RuntimeNotFoundException or COMException
            or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Also happens when the player was closed before the browser was ready.
            if (_browser == browser)
            {
                ShowProblem();
            }

            return;
        }

        if (_browser == browser)
        {
            Restrict(browser.CoreWebView2);
            Play();
        }
    }

    private void Restrict(CoreWebView2 core)
    {
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsStatusBarEnabled = false;
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.NavigationStarting += (_, e) =>
            e.Cancel = !e.Uri.StartsWith("data:", StringComparison.Ordinal) && e.Uri != "about:blank";
        core.ContainsFullScreenElementChanged += (_, _) => FollowFullScreen(core.ContainsFullScreenElement);
        core.WebMessageReceived += (_, e) => OnMessage(e.TryGetWebMessageAsString());
    }

    private void Play()
    {
        if (_browser?.CoreWebView2 is { } core && Address is { } address)
        {
            core.NavigateToString(Page.Replace("ADDRESS", JsonSerializer.Serialize(address), StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// The page can only fill its own control, so the browser moves to a window that covers the screen and back.
    /// </summary>
    private void FollowFullScreen(bool isWanted)
    {
        if (_browser is null || isWanted == _fullScreen is not null)
        {
            return;
        }

        if (isWanted)
        {
            Child = null;
            _fullScreen = CreateFullScreen(Window.GetWindow(this)!);
            _fullScreen.Content = _browser;
            _fullScreen.Show();
            _fullScreen.WindowState = WindowState.Maximized;
        }
        else
        {
            CloseFullScreen();
            Child = _browser;
        }

        _browser.Focus();
    }

    private Window CreateFullScreen(Window owner)
    {
        // It opens on the owner's screen, small, and only then fills it: otherwise it lands on the main screen.
        var window = new Window
        {
            Owner = owner,
            Title = "Trailer",
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = System.Windows.Media.Brushes.Black,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 640,
            Height = 360,
        };
        window.Closing += (_, _) =>
        {
            // Closed from outside, for example with Alt+F4: that ends the trailer.
            if (_fullScreen == window)
            {
                Stop();
                CloseCommand?.Execute(null);
            }
        };
        return window;
    }

    private void CloseFullScreen()
    {
        var window = _fullScreen;
        _fullScreen = null;
        if (window is not null)
        {
            window.Content = null;
            window.Owner?.Activate();
            window.Close();
        }
    }

    private void OnMessage(string message)
    {
        if (message == "close")
        {
            CloseCommand?.Execute(null);
        }
        else if (message == "failed")
        {
            ShowProblem();
        }
    }

    private void ShowProblem()
    {
        Stop();
        Child = new TextBlock
        {
            Text = "This trailer can't be played right now.",
            Style = (Style)FindResource("Secondary"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    private void Stop()
    {
        CloseFullScreen();
        Child = null;
        _browser?.Dispose();
        _browser = null;
    }
}
