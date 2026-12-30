# Building a release

A release is a single file, `LeagueAutoAccept.exe`, attached to a GitHub release. The version comes from git, so there is no version number to change by hand.

The examples release 4.0.1. Run the commands in PowerShell from the repository root.

## Before you start

You need:

- Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) or later
- the full git history and tags, because the version is worked out from them: `git fetch --tags`, and not a shallow clone
- write access to [sweetriverfish/LeagueAutoAccept](https://github.com/sweetriverfish/LeagueAutoAccept). The app looks for updates there, and the download link in the README points there

## 1. Prepare the release branch

Create the branch, named after the version, and commit the last fixes to it:

```powershell
git switch -c release/4.0.1
```

Check the version. It should be a beta of the version that you are going to release, such as `4.0.1-beta.2`:

```powershell
dotnet tool restore
dotnet gitversion
```

Run the tests:

```powershell
dotnet test LeagueAutoAccept_Tests
```

## 2. Tag the release

Commit everything first, then tag the last commit of the branch:

```powershell
git status
git tag -a v4.0.1 -m "Version 4.0.1"
```

Tag before building. A build of a commit without the tag is still a beta. Don't push the tag until the build has been checked, so that it can still be moved.

## 3. Build the exe

Start with an empty output folder:

```powershell
if (Test-Path publish) { Remove-Item publish -Recurse }
dotnet publish LeagueAutoAccept -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=embedded -o publish
```

`publish` should contain only `LeagueAutoAccept.exe`, about 3 MB. Git ignores the folder.

| Option | Why |
|---|---|
| `-c Release` | Debug builds use a separate settings file for each branch |
| `--self-contained false` | Keeps the file small. Users need the .NET 10 Runtime |
| `PublishSingleFile` | Puts the app and its libraries in one file |
| `IncludeAllContentForSelfExtract` | Also puts `Languages` and `NLog.config` in it |
| `DebugType=embedded` | Avoids a separate `.pdb` file |

Don't leave out `IncludeAllContentForSelfExtract`. Without it, `Languages` and `NLog.config` are put next to the exe, and someone who downloads only the exe gets an app without texts and logs. Newer SDKs show warning `NETSDK1244` about this option, which is expected.

## 4. Check the exe

Check the version. `ProductVersion` should start with `4.0.1+`, without `beta`:

```powershell
(Get-Item publish\LeagueAutoAccept.exe).VersionInfo.ProductVersion
```

If GitVersion fails, the build shows a warning and the version is `4.0.0-dev`. Don't release that build. Run `dotnet gitversion` to see why it failed.

Then copy only the exe to an empty folder and start it there. Close other copies of the app first. The app acts in League if League is open, so press Space in the main menu to pause it if needed. Check that:

- the menus show normal text
- both languages are offered in the settings
- the info screen shows the right version

If something is wrong, delete the tag with `git tag -d v4.0.1`, fix it, and start again from step 2.

## 5. Publish it

Push the branch and the tag to `sweetriverfish/LeagueAutoAccept`. If you work in a fork, add it as a remote named `upstream` the first time. In a clone of that repository itself, use `origin` instead:

```powershell
git remote add upstream git@github.com:sweetriverfish/LeagueAutoAccept.git
git push upstream release/4.0.1 v4.0.1
```

Create the GitHub release, on the website or with the [GitHub CLI](https://cli.github.com):

```powershell
gh release create v4.0.1 publish\LeagueAutoAccept.exe --repo sweetriverfish/LeagueAutoAccept --verify-tag --title "Version 4.0.1" --notes "- What changed"
```

- Keep the file name `LeagueAutoAccept.exe`, because the download link in the README depends on it.
- Name the tag `v` and then the version. The app compares it with its own version.
- Publishing it as the latest release tells users about the update the next time they start the app. A draft or prerelease doesn't.

## 6. Merge it back

Merge the release branch into `main`, so that `main` has the fixes and the tag:

```powershell
git switch main
git merge release/4.0.1
git push upstream main
```

## Where a released app keeps its files

| Files | Folder |
|---|---|
| Settings | `%AppData%` |
| Languages and `NLog.config` | `%TEMP%\.net\LeagueAutoAccept\<id>`, extracted when the app starts |
| Logs | `logs` in that same folder, so not next to the exe |
