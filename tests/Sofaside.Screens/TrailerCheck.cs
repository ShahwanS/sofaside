using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Sofaside.App.GamePages;
using Sofaside.App.Input;
using Sofaside.App.Shell;

namespace Sofaside.Screens;

/// <summary>Plays a real trailer.</summary>
internal static class TrailerCheck
{
    /// <summary>The video has to move, with sound, and the browser has to go away afterwards.</summary>
    public static async Task RunAsync(
        ShellWindow window, GameViewModel page, string output, bool showsFullScreen, Func<string, Task> capture)
    {
        if (page.Media.FirstOrDefault(item => item.IsTrailer) is not { } trailer)
        {
            return;
        }

        trailer.OpenCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(1));
        var browser = Tour.FindAll<WebView2>(window).Single();
        browser.CoreWebView2.IsMuted = true;
        await Task.Delay(TimeSpan.FromSeconds(7));
        var state = await browser.ExecuteScriptAsync(
            "(v => [v.currentTime, v.videoWidth, v.webkitAudioDecodedByteCount, v.error && v.error.message])"
            + "(document.querySelector('video'))");
        Console.WriteLine($"Trailer: seconds, width, sound, problem = {state}");
        using (var file = File.Create(Path.Combine(output, "trailer.png")))
        {
            await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
        }

        await capture("trailer-window");
        if (showsFullScreen)
        {
            await CheckFullScreen(window, browser);
        }

        using var process = Process.GetProcessById((int)browser.CoreWebView2.BrowserProcessId);

        // Not awaited: the key closes the browser, which then may never answer.
        _ = browser.CoreWebView2.CallDevToolsProtocolMethodAsync(
            "Input.dispatchKeyEvent", """{ "type": "keyDown", "key": "Escape", "windowsVirtualKeyCode": 27 }""");
        await Task.Delay(700);
        if (Tour.FindAll<WebView2>(window).Any())
        {
            throw new InvalidOperationException("Escape didn't close the trailer player.");
        }

        if (!process.WaitForExit(TimeSpan.FromSeconds(8)))
        {
            throw new InvalidOperationException("The browser is still running after the trailer was closed.");
        }

        await CheckPressBeside(window, trailer);
    }

    /// <summary>Asks the window what lies under the edge of the trailer, and presses there.</summary>
    private static async Task CheckPressBeside(ShellWindow window, MediaViewModel trailer)
    {
        trailer.OpenCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(3));
        var browser = Tour.FindAll<WebView2>(window).Single();
        var corner = browser.TranslatePoint(default, window);
        foreach (var beside in new[] { new Point(corner.X - 8, 400), new Point(700, corner.Y - 4) })
        {
            var hit = (UIElement)window.InputHitTest(beside);
            hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonDownEvent,
                Source = hit,
            });
            await Task.Delay(700);
            if (Tour.FindAll<WebView2>(window).Any())
            {
                throw new InvalidOperationException($"A press at {beside} didn't close the trailer player.");
            }

            trailer.OpenCommand.Execute(null);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        ControllerCommands.Run((ShellViewModel)window.DataContext, GamepadButtons.B);
        await Task.Delay(700);
        if (Tour.FindAll<WebView2>(window).Any() || window.DataContext is ShellViewModel { Page: not GameViewModel })
        {
            throw new InvalidOperationException("B has to close the trailer player and stay on the page.");
        }
    }

    /// <summary>Covers the real screen for a moment, so it only runs when asked for.</summary>
    private static async Task CheckFullScreen(ShellWindow window, WebView2 browser)
    {
        // Browsers refuse full screen in a window that isn't in front.
        window.Activate();
        browser.Focus();
        await DoubleClick(browser);
        await Task.Delay(TimeSpan.FromSeconds(2));
        var full = Window.GetWindow(browser)!;
        var size = PresentationSource.FromVisual(full)!.CompositionTarget.TransformToDevice
            .Transform(new Point(browser.ActualWidth, browser.ActualHeight));
        var state = await browser.ExecuteScriptAsync(
            "(v => [innerWidth, innerHeight, screen.width, screen.height, v.currentTime, v.paused])"
            + "(document.querySelector('video'))");
        await DoubleClick(browser);
        await Task.Delay(TimeSpan.FromSeconds(1));
        var after = await browser.ExecuteScriptAsync("document.querySelector('video').currentTime");
        Console.WriteLine($"Full screen: {size}, page = {state}, later = {after}");
        if (full == window || Window.GetWindow(browser) != window || full.IsVisible)
        {
            throw new InvalidOperationException("The trailer didn't go to full screen and back.");
        }
    }

    /// <summary>Two quick clicks on the video. Browsers only allow full screen after real input.</summary>
    private static async Task DoubleClick(WebView2 browser)
    {
        for (var click = 1; click <= 2; click++)
        {
            foreach (var type in new[] { "mousePressed", "mouseReleased" })
            {
                await browser.CoreWebView2.CallDevToolsProtocolMethodAsync(
                    "Input.dispatchMouseEvent",
                    JsonSerializer.Serialize(new { type, x = 300, y = 200, button = "left", clickCount = click }));
            }
        }
    }
}
