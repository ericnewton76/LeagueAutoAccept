# Automatic queue accepter for League of Legends
Ever wanted to go pee or grab something but you're already 10 minutes into the queue? LeagueAutoAccept is a C# console app made using the LCU API to automatically accept queue and more!

## Screenshot
![LeagueAutoAccept Screenshot](screenshot.png?raw=true)

## Warnings/Disclaimer
- Be aware that the use of the LCU API is not allowed on the Korean server (which this application does)
- This application is not endorsed nor approved by Riot
- It's basically a gray area but should be fine to use on servers other than Korea

## Download/How to run
- Download the latest release from releases or from [here](https://github.com/sweetriverfish/LeagueAutoAccept/releases/latest/download/LeagueAutoAccept.exe)
- If the application fails to launch, chances are you don't have .NET 10 Runtime installed. You can find the latest version [here](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

## Features
- Automatically accept queue
- Pick a champion for the two roles you queue for, with two alternates for when it's banned or taken. If you get another role, or queue as Fill, the picks of the role you get are used, or you ban and pick yourself if there are none
- Or choose picks for every role ("Show every role" in the main menu)
- Choose one of your own rune pages, or one that League recommends for the champion, and summoner spells for each champion (junglers always get Smite)
- Choose two bans for each role, in order of priority. The second is for when the first is banned already or a teammate wants it. If a teammate wants it, the app first waits until 20 seconds into the ban phase, so that you can ban something yourself
- Can instalock
- See what the app does next in the main menu, such as accepting, picking or banning, with a countdown
- Press Space in the main menu to pause everything the app does in League, and again to resume. The window title shows when it's paused. A pause isn't saved, so the app always starts enabled
- Change the settings while League is closed. Champions and summoner spells can be chosen once League was open with the app running, and then every champion is offered, also ones you don't own. Choosing runes needs League to be open
- Send a chat message when entering lobby

## Planned
- Manual runes creator, maybe

## Notes and stuff
- You can build your rune page via collection>runes. The last rune page you clicked is the currently selected one.
- Mac os is (currently) not supported
- Feel free to suggest stuff
- If it looks like I don't know what I'm doing that's probably because I don't know what I'm doing

## Development
Debug builds of a git branch other than `main` have their own settings file in `%AppData%`, such as `LeagueAutoAccept.feature-role-picks.settings.json`, so that branches don't overwrite each other's settings. It starts as a copy of `LeagueAutoAccept.settings.json`, which `main` and release builds use. The branch is read when building, so build again after switching to another one.

### Versions
[GitVersion](https://gitversion.net) works out the version from git when building, so there is no version number to change by hand. Building therefore needs a clone with the full history, not a zip of the source. Code can read the version, commit and branch from the generated class `GitVersionInformation`. To see the version of the current commit, run `dotnet tool restore` once and then `dotnet gitversion`. The last number of an alpha or beta goes up with every commit.

| Branch | Version |
| --- | --- |
| `release/4.0` | `4.0-beta.274` |
| `main` | `4.0-alpha.274` |
| `feature/role-picks` | `4.0-role-picks.1` |
| a commit with the tag `v4.0.0` | `4.0` |

See [Building a release](docs/releasing.md) for how to release a version.

## License
Distributed under the MIT License. See [LICENSE](LICENSE) for more information.
