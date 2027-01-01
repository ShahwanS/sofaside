# Privacy

Sofaside has no account, no server, no ads and no usage statistics. Its developer receives nothing from it. What Sofaside
knows about you stays on your PC, apart from the requests listed below.

## What stays on your PC

Everything is in the `data` folder next to the program. In a folder that only administrators may change, such as
Program Files, it is in `%LOCALAPPDATA%\Sofaside` instead.

- Your games, hours, the times you played, and your settings
- Pictures, descriptions and your Steam wishlist, so they don't have to be fetched again
- A copy of the library for each of the last seven days Sofaside was used
- Sign-ins to stores, encrypted by Windows for your user on this PC. They are not part of the copies
- What the browser behind sign-in pages and trailers needs
- A small log of things that went wrong. It can contain game names and folders, and is never sent

Two choices are kept in Windows' registry, where the installer finds them too: *Start with Windows* and *Update
automatically*. Both are off until you switch them on.

To count hours, Sofaside looks every few seconds at which programs are running. It only saves the times of games in your
library. It reads what the stores left on your PC, such as which Steam account signed in last, and never changes it.

## What is sent, and to whom

Every request also shows the receiver your IP address, as any website sees it.

**When *Look games up online* is on.** You choose this on the first page, and can change it in Settings.

| Who | What for | What is sent |
| --- | --- | --- |
| Steam | Descriptions, pictures, trailers, free games | Game names or numbers, your country |
| Steam | Your wishlist | Your Steam ID, your country |
| Steam | Other games by the same developer | The developer's name, your country |
| Wikidata | Critics' scores | The game's Steam number |
| GOG | Descriptions, pictures, free games | Game names or numbers, your country |
| GOG | Whether your GOG games need an update, a few times a day | Game numbers |
| Blizzard | Whether your Battle.net games need an update, a few times a day | The games' short names |
| Riot | Whether your Riot games need an update, a few times a day | The games' short names |
| itch.io | Whether your itch.io games need an update, a few times a day | Game numbers |
| Microsoft | Whether your Xbox games need an update. Windows asks for Sofaside | Game numbers |
| Steam | Patch notes, to tell whether EA, Rockstar and Ubisoft games need an update | Game numbers |
| Microsoft | Descriptions and pictures | Game names or numbers |
| Epic | Free games | Your country |
| GamerPower | Free games in other shops | Nothing about you |
| GitHub | A new version of Sofaside, once a day | The version you have |

Pictures come from the stores' own picture servers.

**When there is a new version.** Sofaside only tells you about it, and downloads it from GitHub when you press *Update*.
If you switch on *Update automatically*, it downloads new versions by itself and installs them when you close it. It then
asks GitHub once a day even when *Look games up online* is off. It also asks when you press *Look now*.

**When you sign in to a store.** This is optional. You sign in on the store's own page, and Sofaside never sees your
password. It keeps the key the store hands out, and uses it to ask that store which games you own and, for GOG, how long
you played and for the games you install. This goes on until you sign out, also when *Look games up online* is off.
While that is on, Sofaside also asks Epic for the newest version of each game, to tell which of yours need an update.

**When you open something.** Links open in your browser, and games open in their stores. From there on, those apply
their own rules.

Sign-in pages and trailers are shown with Microsoft Edge WebView2, a part of Windows with its own
[privacy statement](https://privacy.microsoft.com/privacystatement).

## Your choices

- Turn off *Look games up online*, *Count hours in the background*, *Start with Windows* and *Update automatically* in
  Settings.
- Sign out of a store in Sofaside. This deletes its key from your PC.
- Remove Sofaside with *Also delete my library and hours*, or delete the `data` folder. Then everything it kept is gone.

What a store or GitHub keeps about a request is up to them. Ask them to see or delete it.
