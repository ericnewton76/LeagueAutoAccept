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
- Pick a champion for the two roles you queue for, with two alternates for when it's banned or taken. If you get another role, your fallback picks are used, or you ban and pick yourself if there are none
- Or choose picks for every role ("Show every role" in the settings)
- Choose one of your own rune pages and summoner spells for each champion (junglers always get Smite)
- Choose two bans for each role, in order of priority. The second is for when the first is banned already or a teammate wants it
- Can instalock
- Send a chat message when entering lobby

## Planned
- Automatic runes picker (from the premade sets)
- Manual runes creator, maybe

## Notes and stuff
- You can build your rune page via collection>runes. The last rune page you clicked is the currently selected one.
- Mac os is (currently) not supported
- Feel free to suggest stuff
- If it looks like I don't know what I'm doing that's probably because I don't know what I'm doing

## Development
Every build uses the same settings file in `%AppData%`. To run several branches at once, set the environment variable `LEAGUEAUTOACCEPT_SETTINGS_DIR` to a different folder for each one, so that they don't overwrite each other's settings. The folder is created when the settings are saved.

## License
Distributed under the MIT License. See [LICENSE](LICENSE) for more information.
