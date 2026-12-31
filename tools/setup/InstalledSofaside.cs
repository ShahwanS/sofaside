using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Sofaside.Setup
{
    /// <summary>Sofaside in one folder, with its shortcuts and its place in Windows' list of apps.</summary>
    internal sealed class InstalledSofaside
    {
#if TEST
        private const string Suffix = " Setup Test";
#else
        private const string Suffix = "";
#endif
        private const string Program = "Sofaside";
        private const string Name = Program + Suffix;
        private const string Uninstaller = "Uninstall.exe";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;
        private const string OwnKey = @"Software\" + Name;
        private const string UpdatesValue = "UpdateAutomatically";
        private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupHelper = Program + " hours helper";

        // Where Windows notes what was switched off in Task Manager. An odd first byte means off.
        private const string StartupAllowedKey =
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        private static readonly string LocalData =
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        private InstalledSofaside(string folder)
        {
            Folder = Path.GetFullPath(folder).TrimEnd('\\');
        }

        public string Folder { get; private set; }

        public bool IsThere { get { return File.Exists(App); } }

        /// <summary>Whether Windows will ask for an administrator.</summary>
        public bool NeedsPermission { get { return !FolderAccess.CanWrite(Folder); } }

        private string App { get { return Path.Combine(Folder, Program + ".exe"); } }

        /// <summary>The library. Programs may not write everywhere, and then it's in the person's own folder.</summary>
        private string Data
        {
            get
            {
                return FolderAccess.IsForEveryone(Folder) || NeedsPermission
                    ? Path.Combine(LocalData, Name)
                    : Path.Combine(Folder, "data");
            }
        }

        private static string MenuShortcut
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); }
        }

        private static string DesktopShortcut
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Name + ".lnk");
            }
        }

        /// <summary>The one that was installed before, or else the usual place, which needs no administrator.</summary>
        public static InstalledSofaside Find()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
            {
                var folder = key == null ? null : key.GetValue("InstallLocation") as string;
                var before = string.IsNullOrEmpty(folder) ? null : new InstalledSofaside(folder);
                return before != null && before.IsThere
                    ? before
                    : new InstalledSofaside(Path.Combine(LocalData, "Programs", Name));
            }
        }

        /// <summary>Whether this one takes over from an Alcove, as Sofaside was called before version 0.3.0.</summary>
        public static bool ReplacesAlcove { get { return new FormerAlcove(Suffix).IsThere; } }

        public static InstalledSofaside In(string folder) { return new InstalledSofaside(folder); }

        /// <summary>In a folder of its own inside the one that was chosen, unless that already is one.</summary>
        public static InstalledSofaside Inside(string chosen)
        {
            var isOwn = string.Equals(Path.GetFileName(chosen.TrimEnd('\\')), Name, StringComparison.OrdinalIgnoreCase);
            return new InstalledSofaside(isOwn ? chosen : Path.Combine(chosen, Name));
        }

        public bool HasDesktopShortcut
        {
            get { return File.Exists(DesktopShortcut); }
            set
            {
                if (value) { AddShortcut(DesktopShortcut); }
                else { File.Delete(DesktopShortcut); }
            }
        }

        public bool StartsWithWindows
        {
            get
            {
                var allowed = Read(StartupAllowedKey, Name) as byte[];
                var isSwitchedOff = allowed != null && allowed.Length > 0 && allowed[0] % 2 == 1;
                return IsOurs(Read(StartupKey, Name)) && !isSwitchedOff;
            }
            set
            {
                Forget(StartupAllowedKey, Name);
                if (value) { Write(StartupKey, Name, "\"" + App + "\" --minimised"); }
                else { Forget(StartupKey, Name); }
            }
        }

        public bool UpdatesAutomatically
        {
            get { return object.Equals(Read(OwnKey, UpdatesValue), 1); }
            set { Write(OwnKey, UpdatesValue, value ? 1 : 0); }
        }

        /// <summary>Also updates an older Sofaside there. Its library stays.</summary>
        public void Install(Action<double> report)
        {
            if (!IsThere && Directory.Exists(Folder)
                && Directory.EnumerateFileSystemEntries(Folder).Any(path => Path.GetFileName(path) != "data"))
            {
                throw new SetupProblem("There are other files in " + Folder + ". Choose another folder.");
            }

            var former = new FormerAlcove(Suffix);
            var replacesFormer = former.IsThere && !Directory.Exists(Data);
            var countsHours = OpenPrograms.Stop(Folder, Program) | (replacesFormer && former.Stop());
            if (NeedsPermission) { new AdministratorStep(Folder, true).Ask(); }
            else { new InstalledFiles(Folder).PutInPlace(report); }

            if (replacesFormer) { former.MoveLibrary(Data); }
            AddShortcut(MenuShortcut);
            Register();
            if (replacesFormer) { former.Remove(); }

            // Sofaside starts it as well, and that one never runs as administrator.
            if (countsHours && !FolderAccess.IsAdministrator)
            {
                Start(Program + ".Tracker.exe", "--data \"" + Data + "\"");
            }
        }

        public void Remove(bool withData)
        {
            OpenPrograms.Stop(Folder, Program);
            var data = Data;
            if (NeedsPermission) { new AdministratorStep(Folder, false).Ask(); }
            else { new InstalledFiles(Folder).Remove(); }

            foreach (var name in new[] { StartupHelper, Name })
            {
                if (IsOurs(Read(StartupKey, name)))
                {
                    Forget(StartupKey, name);
                    Forget(StartupAllowedKey, name);
                }
            }

            File.Delete(MenuShortcut);
            File.Delete(DesktopShortcut);
            if (withData)
            {
                if (Directory.Exists(data)) { Directory.Delete(data, true); }
                InstalledFiles.DeleteIfEmpty(Folder);
                Registry.CurrentUser.DeleteSubKeyTree(OwnKey, false);
            }

            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        public void Open()
        {
            // Explorer never runs as administrator, and hands that on.
            if (FolderAccess.IsAdministrator) { Process.Start("explorer.exe", "\"" + App + "\"").Dispose(); }
            else { Start(Program + ".exe", ""); }
        }

        private void Start(string program, string arguments)
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Folder, program), arguments)
            {
                UseShellExecute = false,
                WorkingDirectory = Folder,
            }).Dispose();
        }

        private void AddShortcut(string path)
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = ((dynamic)shell).CreateShortcut(path);
            link.TargetPath = App;
            link.WorkingDirectory = Folder;
            link.Description = "All your games in one place";
            link.Save();
        }

        /// <summary>So Windows lists it under installed apps, with a button to remove it.</summary>
        private void Register()
        {
            Write(UninstallKey, "DisplayName", Name);
            Write(UninstallKey, "DisplayIcon", App);
            Write(UninstallKey, "Publisher", "Sofaside");
            Write(UninstallKey, "InstallLocation", Folder);
            Write(UninstallKey, "UninstallString", "\"" + Path.Combine(Folder, Uninstaller) + "\"");
            Write(UninstallKey, "NoModify", 1);
            Write(UninstallKey, "NoRepair", 1);
            Write(UninstallKey, "EstimatedSize",
                (int)(new DirectoryInfo(Folder).GetFiles().Sum(file => file.Length) / 1024));
        }

        private bool IsOurs(object command)
        {
            var text = command as string;
            return text != null && text.StartsWith("\"" + Folder + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static object Read(string path, string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(path)) { return key == null ? null : key.GetValue(name); }
        }

        private static void Write(string path, string name, object value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(path)) { key.SetValue(name, value); }
        }

        private static void Forget(string path, string name)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(path)) { key.DeleteValue(name, false); }
        }
    }
}
