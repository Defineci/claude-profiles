# Claude Profiles

**Run several Claude Desktop accounts side by side on Windows.**

Claude Profiles is a small tray app. Each account you add gets its own Claude window with its own sign-in, so you can switch between a personal and a work account (or more) without signing out. Settings, MCP servers and skills you set up once are shared with every profile.

English is the default language. The app is also available in Türkçe, Español, Deutsch, Français, Português (Brasil), Italiano, Русский, 日本語, 简体中文 and 한국어 — choose one in **Settings → Language**. (The installer itself speaks English, Turkish, Spanish, German, French, Portuguese, Italian, Russian and Japanese.) Türkçe açıklama için: [README.tr.md](README.tr.md).

> **Unofficial project.** Claude Profiles is a community tool. It is not made by, affiliated with or endorsed by Anthropic. "Claude" is a trademark of Anthropic. You need the official Claude desktop app installed.

## Features

- **Profiles** – every account runs in its own Claude window and data folder. Left-click the tray icon for a quick panel, right-click for *Open* / *Exit*.
- **Skill library** – add a skill (`.zip` or folder with a `SKILL.md`) once and every profile can use it, through a small built-in bridge (`claude-skills`).
- **MCP servers** – paste an MCP server's JSON (or a one-line command) once and it is written to every profile's `claude_desktop_config.json`. You can also import servers that already exist in your main Claude, in the profiles, or in earlier backups.
- **Sync** – copies settings and extensions from your main Claude to the other profiles. It *adds to* each profile's MCP servers and never deletes the ones a profile already has. A backup of the config is made before every change. **Preview changes** shows what a sync would do without changing anything.
- **Per-profile choice** (optional) – by default every MCP server and skill is available in every profile. Turn on *Settings → Choose MCP servers and skills per profile* and each item gets a *Profiles* chip, so you can limit it to some profiles. Your picks are remembered if you turn the setting off again.
- **Profile colors** – pick a color for each profile (the palette button on its card) so the accounts are easy to tell apart in the app and in the tray panel.
- **Start with Windows** (optional), tray balloon on updates, and a **Diagnostics** page that produces a report you can attach to a bug report (paths and key names only, no account or chat data). **Report a problem** opens a small form: you describe what went wrong and the app sends it to the developer together with the diagnostics report (your Windows user name is replaced by a placeholder). If sending is not set up in your copy, it copies the report and opens the GitHub bug page instead.
- **Updates** – checks the GitHub Releases page of this project on start (can be turned off) and can install the new version for you.

## Install

1. Install the official Claude desktop app and sign in once with your main account.
2. Download **`ClaudeProfiles-Setup.exe`** from the [latest release](https://github.com/Defineci/claude-profiles/releases/latest) and run it. No administrator rights are needed.
   Prefer no installer? Download `ClaudeProfiles-Portable.exe` instead and keep it in a permanent folder (the skill bridge remembers the exe's path).
3. Start **Claude Profiles**, press **Add account**, and sign in to the new account in the window that opens.

Windows SmartScreen may warn about an unknown publisher because the files are not code-signed. Choose **More info → Run anyway**. Checksums are published next to the files (`SHA256SUMS.txt`) and the whole source is in this repository.

Requirements: Windows 10/11 (x64) and the Claude desktop app. The .NET runtime is bundled.

## How to use

**Open the app.** Left-click the tray icon for the quick panel, where you can open an account or the app window. Right-click it for the menu: **Add account**, **Skill library**, **Sync settings**, **Close all profiles**, **Start with Windows**, **Open** and **Exit**. Closing the window leaves the app running in the tray.

**Accounts (Profiles page).**

1. Press **Add account**. A new Claude window opens; sign in there.
2. Click a card to open that account.
3. Each card lets you rename the profile, choose its color, close it or remove it. Removing permanently deletes that profile's sign-in, settings and local data.

**Skills (Skill library page).**

1. Press **Add zip** or **Add folder**, or drag a skill `.zip` onto the window. It must contain a `SKILL.md`.
2. If the bridge is not connected everywhere, press **Connect to all profiles**.
3. Close the Claude windows and open them again.

**MCP servers (MCP servers page).**

1. Paste the server's JSON, or a one-line command such as `npx -y @playwright/mcp` with a name.
2. Press **Add and apply to all profiles**.
3. Reopen the Claude windows. To bring in servers you already have, use **Import from existing settings**.

**Sync (Sync page).** Press **Preview changes** first to see what would happen. **Sync now** closes open Claude windows, so finish unsaved writing before you press it.

**Settings and help.** On **Settings** you can change the language, the profile folder, the location of `claude.exe`, start with Windows and per-profile choice. On **Diagnostics** you can copy a report or use **Report a problem**.

## How it works

- A profile is just a separate Claude data folder: the app starts `claude.exe --user-data-dir=<folder>\profilN`. Profile folders live in `%LOCALAPPDATA%\ClaudeLauncher\Profiles` by default (or in `C:\ClaudeProfiles` if that folder already exists). Change it in *Settings*.
- The skill bridge is this same exe started as `ClaudeProfiles.exe --mcp`. It is registered as the `claude-skills` MCP server in each profile and serves the skills from the library. Skills do not appear in Claude's own *Customize → Skills* list, but Claude can read and follow them.
- Changes to MCP servers or the bridge take effect after Claude windows are reopened.
- Settings and the log are stored in `%LOCALAPPDATA%\ClaudeLauncher`.

## Privacy

No telemetry, no account, no background service. The network requests the app makes are the optional update check to `api.github.com` (and the download from `github.com` when you choose to update), and a problem report **only when you press Send** in the *Report a problem* form (what you typed plus the diagnostics report). Nothing else about you or your accounts is sent. Uninstalling removes the skill bridge entry from your profiles; your profiles, accounts and skills are not deleted.

## Build from source

Requires the .NET 8 SDK on Windows.

```bat
build.bat                 :: dist\ClaudeProfiles.exe (single file, self-contained)
build.bat installer       :: also installer-out\ClaudeProfiles-Setup.exe (needs Inno Setup 6)
```

The non-UI logic is covered by a console test harness that also runs on Linux/macOS:

```sh
dotnet build tests/Verify/Verify.csproj -c Release
TESTLANG=en dotnet tests/Verify/bin/Release/net8.0/Verify.dll   # TESTLANG=tr runs it with the Turkish UI
```

## Releasing (maintainers)

Raise `<Version>` in `src/ClaudeLauncher/ClaudeLauncher.csproj` and push to `main`. When no release `v<Version>` exists yet, the GitHub Actions workflow builds the app and installer on Windows, creates the tag and release, and attaches `ClaudeProfiles-Setup.exe`, `ClaudeProfiles-Portable.exe` and `SHA256SUMS.txt` to the release. The in-app updater looks for `ClaudeProfiles-Setup.exe` on the latest release. The version number comes from the `.csproj`.

### Where problem reports go

The release workflow reads an optional repository secret `REPORT_WEBHOOK` (a Discord webhook URL, or any HTTPS endpoint that accepts a JSON `POST` with `message`, `contact` and `report` fields) and builds it into the exe. Without the secret, builds simply fall back to opening GitHub's *new issue* page. Forks do not need to set anything.

## Adding a language

All UI text is written as `Loc.T("English", "Türkçe")` in the source. English and Turkish live in the code; every other language is one JSON file in `src/ClaudeLauncher/Assets/Lang/` (`es.json`, `de.json`, …): a list of `{"en": …, "tr": …, "t": "your translation"}` entries, where the pair `en` + `tr` identifies the text. To add a language, copy an existing file, translate the `t` values (keep `{0}`-style placeholders and line breaks), and add one line to the `Languages` list in `Core/Loc.cs`. A text without a translation simply stays English. Pull requests that add a language (or fix wording) are welcome; open an issue first if you plan a bigger change.

## License

[MIT](LICENSE)
