<img src="src/Sofaside.App/sofaside.svg" width="96" alt="">

# Sofaside

All your PC games in one place, whichever store they came from. A native Windows app that starts quickly, counts your
hours and stays out of the way.

![The home page, with the game played last and the most played games](docs/home.webp)

- Finds games from Steam, Epic, GOG, Xbox, EA, Ubisoft Connect, Battle.net, Riot, Rockstar, Amazon, itch.io and Humble,
  and games that didn't come from a store
- Counts hours for all of them, also while it is closed
- Shows descriptions, screenshots, trailers, your Steam wishlist, and what the stores give away for free
- Tells you when there is a new version, or updates by itself if you like
- Works with a mouse, a keyboard or a controller, with a couch mode for the TV

## Get it

Get `Sofaside-Setup` from the [newest release](../../releases/latest), open it and press **Install**. It needs 64-bit
Windows 10 or 11 and nothing else. You can choose the folder; only one like Program Files needs an administrator. The
first page shows what it found and asks what it may do. There is also a zip that runs from any folder.

Sofaside isn't signed, so Windows may say it protected your PC. If you trust where you got it: **More info**, then
**Run anyway**.

To remove it, use *Installed apps* in Windows. It asks whether your library and hours should go too. For the zip, turn
off *Count hours in the background* and *Start with Windows* in Settings, close Sofaside and delete its folder.

## What it does with your data

It stays on your PC, in the `data` folder next to the program. There is no Sofaside account and no Sofaside server.
[PRIVACY.md](PRIVACY.md) lists what is kept, and what is sent to whom.

## Something doesn't work?

[Report it here](../../issues/new/choose). Ideas are welcome there too.

## Build and test

    dotnet build Sofaside.slnx
    dotnet test Sofaside.slnx
    powershell -File tools\package.ps1
    powershell -File tools\setup.ps1

The last two make the zip and the installer for other people, in `artifacts`.

To release a version, raise the number in `Directory.Build.props`, write in `ReleaseNotes.cs` what is new, commit, and
run `tools\release.ps1`. Everyone who has Sofaside hears about it within a day.

## Where things are

| Project | Job | May use |
| --- | --- | --- |
| `Sofaside.Core` | The rules: games, hours, order, suggestions | nothing |
| `Sofaside.Stores` | Reads the stores, and folders with games in them | Core |
| `Sofaside.Infrastructure` | Database, artwork, web lookups | Core |
| `Sofaside.App` | The window and its screens | all of the above |
| `Sofaside.Tracker` | Small background program that counts hours | Core, Infrastructure |

`tests/Sofaside.Architecture.Tests` fails the build when a project reaches upwards, takes an unagreed package,
or has lines over 120 characters or files over 300 lines.

To add a store, write a class that implements `IGameStore` and add it to `KnownStores`.

## License

[MIT](LICENSE). Parts by other people are in [THIRD-PARTY.md](THIRD-PARTY.md).
