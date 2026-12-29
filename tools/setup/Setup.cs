// One small program that installs Sofaside, or removes it. It's written for the .NET Framework that every Windows 10
// and 11 already has, and its compiler only knows C# 5. With Sofaside packed inside it installs, without it uninstalls.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Sofaside setup")]
[assembly: AssemblyProduct("Sofaside")]

namespace Sofaside.Setup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] arguments)
        {
            var quiet = arguments.Contains("--quiet");
            var place = new InstalledSofaside();
            if (!Payload.Exists && !arguments.Contains("--from-copy"))
            {
                return RunFromCopy(arguments);
            }

            if (quiet)
            {
                try
                {
                    if (Payload.Exists) { place.Install(delegate { }); }
                    else { place.Remove(arguments.Contains("--with-data")); }
                    return 0;
                }
                catch (Exception problem)
                {
                    Console.Error.WriteLine(problem);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupWindow(place, Payload.Exists));
            return 0;
        }

        // A program can't delete itself while it runs, so the uninstaller works from a copy.
        private static int RunFromCopy(string[] arguments)
        {
            var copy = Path.Combine(Path.GetTempPath(), "sofaside-uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Application.ExecutablePath, copy);
            using (var process = Process.Start(new ProcessStartInfo(copy,
                string.Join(" ", arguments.Concat(new[] { "--from-copy" }))) { UseShellExecute = false }))
            {
                return 0;
            }
        }
    }

    internal static class Payload
    {
        private const string Name = "sofaside.zip";

        public static bool Exists
        {
            get { return Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains(Name); }
        }

        public static ZipArchive Open()
        {
            return new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream(Name));
        }
    }

    internal sealed class SetupProblem : Exception
    {
        public SetupProblem(string message) : base(message) { }
    }

    /// <summary>Sofaside in the user's own programs folder, which needs no administrator.</summary>
    internal sealed class InstalledSofaside
    {
#if TEST
        private const string Suffix = " Setup Test";
#else
        private const string Suffix = "";
#endif
        private const string DataFolder = "data";
        private const string Uninstaller = "Uninstall.exe";
        private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Aside = ".before-update";

        private readonly string _program;
        private readonly string _name;
        private readonly string _folder;

        public InstalledSofaside() : this("Sofaside") { }

        private InstalledSofaside(string program)
        {
            _program = program;
            _name = program + Suffix;
            _folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", _name);
        }

        /// <summary>What Sofaside was called up to version 0.3.0.</summary>
        public static InstalledSofaside Former { get { return new InstalledSofaside("Alcove"); } }

        private string App { get { return Path.Combine(_folder, _program + ".exe"); } }

        private string Data { get { return Path.Combine(_folder, DataFolder); } }

        private string UninstallKey
        {
            get { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _name; }
        }

        private string HelperStartup { get { return _program + " hours helper"; } }

        private string Shortcut
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), _name + ".lnk");
            }
        }

        public bool IsThere { get { return File.Exists(App); } }

        /// <summary>Also updates an older Sofaside there. Its data stays.</summary>
        public void Install(Action<double> report)
        {
            var former = Former;
            var replacesFormer = former.IsThere && !Directory.Exists(Data);
            var countsHours = StopEverything() | (replacesFormer && former.StopEverything());
            var done = new List<string>();
            try
            {
                using (var zip = Payload.Open())
                {
                    var files = zip.Entries.Where(entry => entry.Name.Length > 0).ToList();
                    foreach (var file in files)
                    {
                        PutInPlace(file, done);
                        report((double)done.Count / files.Count);
                    }
                }

                if (replacesFormer) { TakeOverLibrary(former); }
            }
            catch
            {
                done.ForEach(PutBack);
                throw;
            }

            done.ForEach(path => File.Delete(path + Aside));
            AddShortcut();
            Register();
            if (replacesFormer) { former.Remove(false); }
            if (countsHours) { Start(_program + ".Tracker.exe", "--data \"" + Data + "\""); }
        }

        private void TakeOverLibrary(InstalledSofaside former)
        {
            if (!Directory.Exists(former.Data)) { return; }
            Directory.Move(former.Data, Data);
            foreach (var file in Directory.GetFiles(Data).Concat(
                Directory.Exists(Data + @"\backups") ? Directory.GetFiles(Data + @"\backups") : new string[0]))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith("alcove", StringComparison.Ordinal))
                {
                    File.Move(file, Path.Combine(Path.GetDirectoryName(file), "sofaside" + name.Substring(6)));
                }
            }
        }

        public void Remove(bool withData)
        {
            StopEverything();
            using (var startup = Registry.CurrentUser.OpenSubKey(StartupKey, true))
            {
                var command = startup == null ? null : startup.GetValue(HelperStartup) as string;
                if (command != null && command.IndexOf(_folder + "\\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    startup.DeleteValue(HelperStartup);
                }
            }

            File.Delete(Shortcut);
            if (Directory.Exists(_folder))
            {
                foreach (var file in Directory.GetFiles(_folder)) { File.Delete(file); }
                foreach (var folder in Directory.GetDirectories(_folder))
                {
                    if (withData || !string.Equals(folder, Data, StringComparison.OrdinalIgnoreCase))
                    {
                        Directory.Delete(folder, true);
                    }
                }

                if (!Directory.EnumerateFileSystemEntries(_folder).Any()) { Directory.Delete(_folder); }
            }

            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        public void Open() { Start(_program + ".exe", ""); }

        private void Start(string program, string arguments)
        {
            Process.Start(new ProcessStartInfo(Path.Combine(_folder, program), arguments)
            {
                UseShellExecute = false,
                WorkingDirectory = _folder,
            }).Dispose();
        }

        private void PutInPlace(ZipArchiveEntry file, List<string> done)
        {
            var target = Path.GetFullPath(Path.Combine(_folder, file.FullName));
            if (!target.StartsWith(_folder + "\\", StringComparison.OrdinalIgnoreCase))
            {
                throw new SetupProblem("This installer is damaged. Get it again.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target));
            if (File.Exists(target))
            {
                File.Delete(target + Aside);
                File.Move(target, target + Aside);
            }

            done.Add(target);
            file.ExtractToFile(target);
        }

        private static void PutBack(string path)
        {
            File.Delete(path);
            if (File.Exists(path + Aside)) { File.Move(path + Aside, path); }
        }

        /// <returns>Whether the hours helper was running.</returns>
        private bool StopEverything()
        {
            if (Running(_program).Any()) { throw new SetupProblem(_program + " is open. Close it and try again."); }
            var helpers = Running(_program + ".Tracker").ToList();
            if (helpers.Count == 0) { return false; }

            EventWaitHandle signal;
            if (EventWaitHandle.TryOpenExisting(_program + ".HoursHelper.Stop", out signal))
            {
                signal.Set();
                signal.Dispose();
            }

            if (!helpers.All(helper => helper.WaitForExit(20000)))
            {
                throw new SetupProblem("The hours helper didn't stop. Restart your PC and try again.");
            }

            return true;
        }

        /// <summary>Only the ones from this folder. Someone may have a second Sofaside elsewhere.</summary>
        private IEnumerable<Process> Running(string name)
        {
            return Process.GetProcessesByName(name).Where(process =>
            {
                try
                {
                    return process.MainModule.FileName.StartsWith(_folder + "\\", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    return false;
                }
            });
        }

        private void AddShortcut()
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = ((dynamic)shell).CreateShortcut(Shortcut);
            link.TargetPath = App;
            link.WorkingDirectory = _folder;
            link.Description = "All your games in one place";
            link.Save();
        }

        /// <summary>So Windows lists it under installed apps, with a button to remove it.</summary>
        private void Register()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", _name);
                key.SetValue("DisplayIcon", App);
                key.SetValue("Publisher", "Sofaside");
                key.SetValue("InstallLocation", _folder);
                key.SetValue("UninstallString", "\"" + Path.Combine(_folder, Uninstaller) + "\"");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
                key.SetValue("EstimatedSize", (int)(new DirectoryInfo(_folder).GetFiles().Sum(f => f.Length) / 1024));
            }
        }
    }

    internal sealed class SetupWindow : Form
    {
        private static readonly Color Page = Color.FromArgb(14, 15, 18);
        private static readonly Color Bright = Color.FromArgb(243, 243, 245);
        private static readonly Color Muted = Color.FromArgb(166, 169, 179);

        private readonly InstalledSofaside _place;
        private readonly bool _installs;
        private readonly Label _message;
        private readonly Button _button;
        private readonly CheckBox _withData;
        private readonly Panel _done;
        private bool _isWorking;

        public SetupWindow(InstalledSofaside place, bool installs)
        {
            _place = place;
            _installs = installs;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = installs ? "Sofaside setup" : "Remove Sofaside";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Page;
            ForeColor = Bright;
            Font = new Font("Segoe UI", 10.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 300);

            Controls.Add(new PictureBox
            {
                Image = new Icon(Icon, 64, 64).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(40, 36), Size = new Size(56, 56),
            });
            Controls.Add(new Label
            {
                Text = "Sofaside", Font = new Font("Segoe UI Semibold", 22), AutoSize = true,
                Location = new Point(108, 40),
            });
            _message = new Label { ForeColor = Muted, Location = new Point(40, 114), Size = new Size(380, 62) };
            _withData = new CheckBox
            {
                Text = "Also delete my library and hours", ForeColor = Bright, AutoSize = true,
                Location = new Point(42, 178), Visible = !installs,
            };
            _done = new Panel { BackColor = Bright, Location = new Point(40, 206), Size = new Size(0, 4) };
            _button = new Button
            {
                FlatStyle = FlatStyle.Flat, BackColor = Bright, ForeColor = Page, Location = new Point(40, 226),
                Size = new Size(150, 42), Font = new Font("Segoe UI Semibold", 10.5f), Cursor = Cursors.Hand,
            };
            _button.FlatAppearance.BorderSize = 0;
            _button.Click += async delegate { await WorkAsync(); };
            Controls.AddRange(new Control[] { _message, _withData, _done, _button });
            AcceptButton = _button;

            _message.Text = !installs ? "This removes the app. Your games stay installed."
                : place.IsThere ? "This updates the Sofaside on this PC. Your library and hours stay."
                : InstalledSofaside.Former.IsThere ? "Alcove is now called Sofaside. Your library and hours move along."
                : "All your PC games in one place. It's installed just for you and takes about 150 MB.";
            _button.Text = !installs ? "Remove" : place.IsThere ? "Update" : "Install";
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        /// <summary>A dark title bar. Older versions of Windows 10 just keep the light one.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            const int darkTitleBar = 20;
            var yes = 1;
            DwmSetWindowAttribute(Handle, darkTitleBar, ref yes, sizeof(int));
            base.OnHandleCreated(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            e.Cancel = _isWorking && e.CloseReason == CloseReason.UserClosing;
            base.OnFormClosing(e);
        }

        private async Task WorkAsync()
        {
            _isWorking = true;
            _button.Enabled = _withData.Enabled = false;
            var full = ClientSize.Width - (2 * _done.Left);
            var progress = new Progress<double>(part => _done.Width = (int)(full * part));
            var withData = _withData.Checked;
            try
            {
                if (_installs)
                {
                    await Task.Run(() => _place.Install(((IProgress<double>)progress).Report));
                    _place.Open();
                    _isWorking = false;
                    Close();
                    return;
                }

                await Task.Run(() => _place.Remove(withData));
                _message.Text = withData ? "Sofaside is gone." : "Sofaside is gone. Your library is kept, in case you "
                    + "install it again.";
                _withData.Visible = _button.Visible = false;
            }
            catch (Exception problem)
            {
                _message.Text = problem is SetupProblem ? problem.Message : "That didn't work: " + problem.Message;
                _button.Text = "Try again";
                _done.Width = 0;
                _button.Enabled = _withData.Enabled = true;
            }

            _isWorking = false;
        }
    }
}
