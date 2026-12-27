using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Alcove.App.Controls;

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
               controlslist="nofullscreen nodownload noremoteplayback"></video>
        <script>
          const video = document.querySelector('video');
          const tell = message => chrome.webview.postMessage(message);
          video.volume = 0.6;
          video.onerror = () => tell('failed');
          addEventListener('keydown', e => { if (e.key === 'Escape' || e.key === 'Backspace') tell('close') });
          video.src = ADDRESS;
        </script>
        """;

    private WebView2? _browser;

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
        core.WebMessageReceived += (_, e) => OnMessage(e.TryGetWebMessageAsString());
    }

    private void Play()
    {
        if (_browser?.CoreWebView2 is { } core && Address is { } address)
        {
            core.NavigateToString(Page.Replace("ADDRESS", JsonSerializer.Serialize(address), StringComparison.Ordinal));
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
        Child = null;
        _browser?.Dispose();
        _browser = null;
    }
}
