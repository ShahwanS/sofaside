# Alcove

All your PC games in one place, whichever store they came from. A native Windows app that starts quickly, counts your
hours and stays out of the way.

- Finds games from Steam, Epic, GOG, Xbox, EA, Ubisoft Connect, Battle.net, Riot, Rockstar, Amazon, itch.io and Humble,
  and games that didn't come from a store
- Counts hours for all of them, also while it is closed
- Shows descriptions, screenshots, trailers, your Steam wishlist, and what the stores give away for free
- Keeps itself up to date
- Works with a mouse, a keyboard or a controller, with a couch mode for the TV

## Get it

Open `Alcove-Setup.exe` and press **Install**. It needs 64-bit Windows 10 or 11 and nothing else, not even an
administrator. The first page shows what it found and asks what it may do. There is also a zip that runs from any
folder.

Alcove isn't signed, so Windows may say it protected your PC. If you trust where you got it: **More info**, then
**Run anyway**.

To remove it, use *Installed apps* in Windows. It asks whether your library and hours should go too. For the zip, turn
off *Count hours in the background* in Settings, close Alcove and delete its folder.

## What it does with your data

It stays on your PC, in the `data` folder next to the program. There is no Alcove account and no Alcove server.
[PRIVACY.md](PRIVACY.md) lists what is kept, and what is sent to whom.

## Build and test

    dotnet build Alcove.slnx
    dotnet test Alcove.slnx
    powershell -File tools\package.ps1
    powershell -File tools\setup.ps1

The last two make the zip and the installer for other people, in `artifacts`.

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

## License

[MIT](LICENSE). Parts by other people are in [THIRD-PARTY.md](THIRD-PARTY.md).
