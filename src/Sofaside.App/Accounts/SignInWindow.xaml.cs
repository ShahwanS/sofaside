using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Sofaside.Core.Stores;

namespace Sofaside.App.Accounts;

/// <summary>
/// Shows a store's own sign-in page until it hands out a code. The browser is private: it forgets everything when
/// the window closes. Sofaside reads no page but the last one.
/// </summary>
public partial class SignInWindow : Window
{
    private readonly IStoreAccount _account;
    private readonly WebView2 _browser = new();

    public SignInWindow(IStoreAccount account, string browserFolder)
    {
        _account = account;
        InitializeComponent();
        Title = "Sign in to " + account.DisplayName;
        Host.Text = account.SignInPage.IdnHost;
        BrowserPlace.Child = _browser;
        Loaded += async (_, _) => await StartAsync(browserFolder);
        Closed += (_, _) => _browser.Dispose();
    }

    /// <summary>Null until the user signed in.</summary>
    public string? Code { get; private set; }

    /// <summary>Asks the user to sign in.</summary>
    /// <returns>The store's code, or null when the user closed the window.</returns>
    public static string? Ask(IStoreAccount account, string browserFolder)
    {
        var window = new SignInWindow(account, browserFolder) { Owner = Application.Current.MainWindow };
        window.ShowDialog();
        return window.Code;
    }

    private async Task StartAsync(string folder)
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, folder);
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            await _browser.EnsureCoreWebView2Async(environment, options);
            Restrict(_browser.CoreWebView2);
            _browser.CoreWebView2.Navigate(_account.SignInPage.AbsoluteUri);
        }
        catch (Exception problem) when (problem is WebView2RuntimeNotFoundException or COMException
            or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            BrowserPlace.Child = null;
            Problem.Text = "The sign-in page couldn't be opened. It needs Microsoft Edge WebView2, which is part of "
                + "Windows 11.";
        }
    }

    private void Restrict(CoreWebView2 core)
    {
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.DownloadStarting += (_, e) => e.Cancel = true;
        core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.NavigationStarting += (_, e) =>
            e.Cancel = !e.Uri.StartsWith("https://", StringComparison.Ordinal) && e.Uri != "about:blank";
        core.SourceChanged += (_, _) => Host.Text = new Uri(core.Source).IdnHost;
        core.NavigationCompleted += async (_, _) => await LookForCodeAsync(core);
    }

    private async Task LookForCodeAsync(CoreWebView2 core)
    {
        var address = new Uri(core.Source);
        if (!_account.IsLastPage(address))
        {
            return;
        }

        var text = await core.ExecuteScriptAsync("document.body.innerText");
        var cookie = _account.Cookie is { } wanted ? await ReadAsync(core, wanted) : null;
        Code = _account.FindCode(
            new LastSignInPage(address, JsonSerializer.Deserialize<string>(text) ?? "", cookie));
        if (Code is not null)
        {
            Close();
        }
    }

    private static async Task<string?> ReadAsync(CoreWebView2 core, SignInCookie wanted)
    {
        var cookies = await core.CookieManager.GetCookiesAsync(wanted.Address.AbsoluteUri);
        return cookies.FirstOrDefault(cookie => cookie.Name == wanted.Name)?.Value;
    }
}
