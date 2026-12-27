# Alcove

A native Windows launcher for all your games. WPF on .NET 10.

## Build and test

    dotnet build Alcove.slnx
    dotnet test Alcove.slnx

## Where things are

| Project | Job | May use |
| --- | --- | --- |
| `Alcove.Core` | The rules: games, hours, order, suggestions | nothing |
| `Alcove.Stores` | Reads Steam, Epic, GOG, Ubisoft, Battle.net and Playnite | Core |
| `Alcove.Infrastructure` | Database, artwork, web lookups | Core |
| `Alcove.App` | The window and its screens | all of the above |
| `Alcove.Tracker` | Small background program that counts hours | Core, Infrastructure |

`tests/Alcove.Architecture.Tests` fails the build when a project reaches upwards, takes an unagreed package,
or has lines over 120 characters or files over 300 lines.
