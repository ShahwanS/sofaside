using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Database;
using Sofaside.Infrastructure.Processes;
using Sofaside.Tracker;

using var instance = new Mutex(initiallyOwned: true, HoursHelper.InstanceName, out var isOnlyOne);
if (!isOnlyOne)
{
    return;
}

using var stop = new EventWaitHandle(false, EventResetMode.AutoReset, HoursHelper.StopSignalName);
var folders = AppFolders.FromArguments(args);
var log = new LogFile(folders.LogFile("helper"));
var database = new SofasideDatabase(folders.Database);
new TrackingLoop(new LibraryStorage(database), new SessionLog(database), log).RunUntil(stop);
