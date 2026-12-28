using Alcove.Infrastructure;
using Alcove.Infrastructure.Database;
using Alcove.Infrastructure.Processes;
using Alcove.Tracker;

using var instance = new Mutex(initiallyOwned: true, HoursHelper.InstanceName, out var isOnlyOne);
if (!isOnlyOne)
{
    return;
}

using var stop = new EventWaitHandle(false, EventResetMode.AutoReset, HoursHelper.StopSignalName);
var folders = AppFolders.FromArguments(args);
var log = new LogFile(folders.LogFile("helper"));
var database = new AlcoveDatabase(folders.Database);
new TrackingLoop(new LibraryStorage(database), new SessionLog(database), log).RunUntil(stop);
