# Shelf

A native Windows launcher for all your games. WPF on .NET 10.

## Build and test

    dotnet build Shelf.slnx
    dotnet test Shelf.slnx

## Where things are

| Project | Job | May use |
| --- | --- | --- |
| `Shelf.Core` | The rules: games, hours, order, suggestions | nothing |
| `Shelf.Stores` | Reads Steam, Epic, GOG, Ubisoft, Battle.net and Playnite | Core |
| `Shelf.Infrastructure` | Database, artwork, web lookups | Core |
| `Shelf.App` | The window and its screens | all of the above |
| `Shelf.Tracker` | Small background program that counts hours | Core, Infrastructure |

`tests/Shelf.Architecture.Tests` fails the build when a project reaches upwards, takes an unagreed package,
or has lines over 120 characters or files over 300 lines.
