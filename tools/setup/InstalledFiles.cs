using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Sofaside.Setup
{
    /// <summary>
    /// The program's own files. A list next to them says which ones they are, because people may put other things in
    /// the folder they chose, and those must never be deleted. Sofaside adds to the list when it updates itself.
    /// </summary>
    internal sealed class InstalledFiles
    {
        private const string Aside = ".before-update";

        private readonly string _folder;
        private readonly string _list;

        public InstalledFiles(string folder)
        {
            _folder = folder;
            _list = Path.Combine(folder, "installed-files.txt");
        }

        /// <summary>All of them or none. Old ones step aside first, and come back when anything goes wrong.</summary>
        public void PutInPlace(Action<double> report)
        {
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

                var before = File.Exists(_list) ? File.ReadAllLines(_list) : new string[0];
                File.WriteAllLines(_list, before.Union(
                    done.Select(path => path.Substring(_folder.Length + 1)), StringComparer.OrdinalIgnoreCase));
            }
            catch
            {
                done.ForEach(PutBack);
                throw;
            }

            done.ForEach(path => File.Delete(path + Aside));
        }

        public void Remove()
        {
            if (!File.Exists(_list)) { throw new SetupProblem("Sofaside isn't in " + _folder + " any more."); }

            var files = File.ReadAllLines(_list).Select(Find).ToList();
            foreach (var file in files.SelectMany(path => new[] { path, path + Aside }).Where(File.Exists))
            {
                File.Delete(file);
            }

            File.Delete(_list);
            foreach (var file in files) { DeleteEmptyFoldersAround(file); }
        }

        private void DeleteEmptyFoldersAround(string file)
        {
            for (var folder = file; folder.Length > _folder.Length;)
            {
                folder = Path.GetDirectoryName(folder);
                DeleteIfEmpty(folder);
            }
        }

        public static void DeleteIfEmpty(string folder)
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }

        private void PutInPlace(ZipArchiveEntry file, List<string> done)
        {
            var target = Find(file.FullName);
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

        /// <summary>Never one outside the folder, whatever a list or a zip says.</summary>
        private string Find(string name)
        {
            var path = Path.GetFullPath(Path.Combine(_folder, name));
            if (!path.StartsWith(_folder + "\\", StringComparison.OrdinalIgnoreCase))
            {
                throw new SetupProblem("This installer is damaged. Get it again.");
            }

            return path;
        }
    }
}
