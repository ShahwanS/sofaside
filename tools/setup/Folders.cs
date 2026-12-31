using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;

namespace Sofaside.Setup
{
    /// <summary>What may be done in a folder. Sofaside decides the same way where its library goes.</summary>
    internal static class FolderAccess
    {
        public static bool IsAdministrator
        {
            get
            {
                return new WindowsPrincipal(WindowsIdentity.GetCurrent())
                    .IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        /// <summary>Tries it, because permissions are too complicated to work out. Leaves nothing behind.</summary>
        public static bool CanWrite(string folder)
        {
            var existed = Directory.Exists(folder);
            try
            {
                Directory.CreateDirectory(folder);
                using (new FileStream(Path.Combine(folder, ".write-test"), FileMode.Create, FileAccess.Write,
                    FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                    return true;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            finally
            {
                if (!existed && Directory.Exists(folder)) { Directory.Delete(folder); }
            }
        }

        /// <summary>In Program Files. There the answer above depends on how the installer was started.</summary>
        public static bool IsForEveryone(string folder)
        {
            return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Any(
                programs => folder.StartsWith(
                    Environment.GetFolderPath(programs) + "\\", StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Puts files in a folder that only administrators may change, or removes them. Only this step runs as one. The
    /// shortcuts and choices belong to the person at the PC, who may not be the administrator.
    /// </summary>
    internal sealed class AdministratorStep
    {
        private const string InstallOption = "--install-files";
        private const string RemoveOption = "--remove-files";
        private const int UserSaidNo = 1223;

        private readonly string _folder;
        private readonly bool _installs;

        public AdministratorStep(string folder, bool installs)
        {
            _folder = folder;
            _installs = installs;
        }

        public static AdministratorStep From(string[] arguments)
        {
            return arguments.Length == 2 && (arguments[0] == InstallOption || arguments[0] == RemoveOption)
                ? new AdministratorStep(arguments[1], arguments[0] == InstallOption)
                : null;
        }

        /// <summary>Windows asks the person, and this waits until it's done.</summary>
        public void Ask()
        {
            var options = (_installs ? InstallOption : RemoveOption) + " \"" + _folder + "\"";
            try
            {
                using (var process = Process.Start(new ProcessStartInfo(Application.ExecutablePath, options)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                }))
                {
                    process.WaitForExit();
                    if (process.ExitCode != 0) { throw Marshal.GetExceptionForHR(process.ExitCode); }
                }
            }
            catch (Win32Exception problem)
            {
                if (problem.NativeErrorCode != UserSaidNo) { throw; }
                throw new SetupProblem("That folder needs an administrator's permission, and Windows didn't get it.");
            }
        }

        /// <summary>Runs as administrator.</summary>
        /// <returns>The exit code: 0, or the number of what went wrong.</returns>
        public int Run()
        {
            try
            {
                var files = new InstalledFiles(_folder);
                if (_installs) { files.PutInPlace(delegate { }); }
                else { files.Remove(); }
                return 0;
            }
            catch (Exception problem)
            {
                return problem.HResult;
            }
        }
    }
}
