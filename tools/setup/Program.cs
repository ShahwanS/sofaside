// One small program that installs Sofaside, or removes it. It's written for the .NET Framework that every Windows 10
// and 11 already has, and its compiler only knows C# 5. With Sofaside packed inside it installs, without it uninstalls.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Sofaside setup")]
[assembly: AssemblyProduct("Sofaside")]

namespace Sofaside.Setup
{
    /// <summary>
    /// Without options it shows its window. "--quiet" works without one, "--folder" says where, and "--with-data"
    /// also deletes the library.
    /// </summary>
    internal static class Program
    {
        private const string FolderOption = "--folder";
        private const string CopyOption = "--from-copy";

        [STAThread]
        private static int Main(string[] arguments)
        {
            var step = AdministratorStep.From(arguments);
            if (step != null) { return step.Run(); }

            if (!Payload.Exists && !arguments.Contains(CopyOption)) { return RunFromCopy(arguments); }

            var folder = arguments.SkipWhile(argument => argument != FolderOption).ElementAtOrDefault(1);
            var place = folder == null ? InstalledSofaside.Find() : InstalledSofaside.In(folder);
            if (arguments.Contains("--quiet"))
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
            var folder = Path.GetDirectoryName(Application.ExecutablePath);
            var options = string.Join(" ", arguments) + " " + CopyOption + " " + FolderOption + " \"" + folder + "\"";
            Process.Start(new ProcessStartInfo(copy, options) { UseShellExecute = false }).Dispose();
            return 0;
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

    /// <summary>Something the person can do something about, said in their words.</summary>
    internal sealed class SetupProblem : Exception
    {
        public SetupProblem(string message) : base(message) { }
    }
}
