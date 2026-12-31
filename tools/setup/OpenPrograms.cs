using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Sofaside.Setup
{
    /// <summary>Windows locks the files of programs that run.</summary>
    internal static class OpenPrograms
    {
        /// <summary>Asks the person to close the app, and stops its hours helper.</summary>
        /// <returns>Whether the helper was running.</returns>
        public static bool Stop(string folder, string program)
        {
            if (Running(folder, program).Any())
            {
                throw new SetupProblem(program + " is open. Close it and try again.");
            }

            var helpers = Running(folder, program + ".Tracker").ToList();
            if (helpers.Count == 0) { return false; }

            EventWaitHandle signal;
            if (EventWaitHandle.TryOpenExisting(program + ".HoursHelper.Stop", out signal))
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

        /// <summary>Only the ones from this folder. Someone may have a second copy elsewhere.</summary>
        private static IEnumerable<Process> Running(string folder, string name)
        {
            return Process.GetProcessesByName(name).Where(process =>
            {
                try
                {
                    return process.MainModule.FileName.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    return false;
                }
            });
        }
    }
}
