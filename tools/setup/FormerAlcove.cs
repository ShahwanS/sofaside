using System;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace Sofaside.Setup
{
    /// <summary>What Sofaside was called before version 0.3.0. It always had the same folder, all to itself.</summary>
    internal sealed class FormerAlcove
    {
        private const string Program = "Alcove";
        private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private readonly string _name;
        private readonly string _folder;

        public FormerAlcove(string suffix)
        {
            _name = Program + suffix;
            _folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", _name);
        }

        public bool IsThere { get { return File.Exists(Path.Combine(_folder, Program + ".exe")); } }

        /// <returns>Whether its hours helper was running.</returns>
        public bool Stop() { return OpenPrograms.Stop(_folder, Program); }

        /// <summary>Copied under another name first, so a library with its real name is always complete.</summary>
        public void MoveLibrary(string to)
        {
            var from = Path.Combine(_folder, "data");
            if (!Directory.Exists(from)) { return; }

            var unfinished = to + ".new";
            if (Directory.Exists(unfinished)) { Directory.Delete(unfinished, true); }
            FileSystem.CopyDirectory(from, unfinished);
            foreach (var file in new[] { unfinished, Path.Combine(unfinished, "backups") }
                .Where(Directory.Exists).SelectMany(Directory.GetFiles))
            {
                var name = Path.GetFileName(file);
                if (name.StartsWith("alcove", StringComparison.Ordinal))
                {
                    File.Move(file, Path.Combine(Path.GetDirectoryName(file), "sofaside" + name.Substring(6)));
                }
            }

            Directory.Move(unfinished, to);
        }

        /// <summary>After its library moved.</summary>
        public void Remove()
        {
            using (var startup = Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                var command = startup.GetValue(Program + " hours helper") as string;
                if (command != null && command.IndexOf(_folder + "\\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    startup.DeleteValue(Program + " hours helper");
                }
            }

            File.Delete(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs), _name + ".lnk"));
            Directory.Delete(_folder, true);
            Registry.CurrentUser.DeleteSubKeyTree(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _name, false);
        }
    }
}
