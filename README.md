# Alcove

All your PC games in one place, whichever store they came from. A native Windows app that starts quickly, counts your
hours and stays out of the way.

- Finds games from Steam, Epic, GOG, Xbox, EA, Ubisoft Connect, Battle.net, Riot, Rockstar, Amazon, itch.io and Humble,
  and games that didn't come from a store
- Counts hours for all of them, also while it is closed
- Shows descriptions, screenshots, trailers, your Steam wishlist, and what the stores give away for free
- Looks back at your year, and keeps itself up to date
- Works with a mouse, a keyboard or a controller, with a couch mode for the TV

## Get it

Unpack `Alcove.zip` anywhere, for example in `Documents`, and open `Alcove.exe`. It needs 64-bit Windows 10 or 11 and
nothing else. The first page shows what it found and asks what it may do.

Alcove isn't signed, so Windows may say it protected your PC. If you trust where you got it: **More info**, then
**Run anyway**.

To remove it, turn off *Count hours in the background* in Settings, close Alcove, delete its folder and, if you added
it, its Start menu entry.

## What it does with your data

Everything stays in the `data` folder next to the program: your library, hours, pictures and backups. There is no
Alcove account and no Alcove server. If you allow it to look games up online, it asks the stores directly and sends
game names, your Steam ID and your country. It also asks GitHub once a day for a new version, and GamerPower for free
games. It reads what the stores left on your PC and never changes it.

## Build and test

    dotnet build Alcove.slnx
    dotnet test Alcove.slnx
    powershell -File tools\package.ps1

The last line makes the zip for other people, in `artifacts`.

To release a version, raise the number in `Directory.Build.props`, write in `ReleaseNotes.cs` what is new, commit, and
run `tools\release.ps1`. Everyone who has Alcove gets it within a day.

## Where things are

| Project | Job | May use |
| --- | --- | --- |
| `Alcove.Core` | The rules: games, hours, order, suggestions | nothing |
| `Alcove.Stores` | Reads the stores, and folders with games in them | Core |
| `Alcove.Infrastructure` | Database, artwork, web lookups | Core |
| `Alcove.App` | The window and its screens | all of the above |
| `Alcove.Tracker` | Small background program that counts hours | Core, Infrastructure |

`tests/Alcove.Architecture.Tests` fails the build when a project reaches upwards, takes an unagreed package,
or has lines over 120 characters or files over 300 lines.

To add a store, write a class that implements `IGameStore` and add it to `KnownStores`.
