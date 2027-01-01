# StickyNote

[简体中文](README.md) · **[Download installer for Windows x64](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-Setup.exe)** · [Portable ZIP](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-win-x64.zip) · [Releases](https://github.com/lexnewgate/stickynote/releases)

A native Windows sticky notes app with optional sync to a private repository in your own GitHub account. Notes work offline. You can open one window per note, pin a shopping list above another app, or find a closed note by searching the notes list.

<p>
  <img src="docs/list-en.png" width="350" alt="Notes list with search and three colored notes">
  <img src="docs/note-en.png" width="305" align="top" alt="Yellow note with a bulleted list and a formatting toolbar">
</p>

## Get started

1. Download and run **[StickyNote-Setup.exe](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-Setup.exe)** on Windows 10 or 11 x64. If you're coming from v1.0.0, choose **Quit** in the tray menu first. The installer keeps your notes and sync settings.
2. Accept the default location and choose whether to create a desktop shortcut or launch at sign-in. No administrator rights are required. StickyNote opens after setup. You can find it in the Start menu later.
3. Write a note. Use **…** to change its color, pin it, show the list, or delete it. Drag the title bar to move it and the edges to resize it.
4. Closing a note keeps it in the list. Double-click the tray icon to reopen the list. Choose **Quit** in the tray menu to exit and remember the open windows.

## Installation and automatic updates

- **Installed edition** defaults to `%LOCALAPPDATA%\Programs\StickyNote` for the current user. Quit the app and use Windows Settings → Installed apps to uninstall it. Your local data and private GitHub repository stay intact.
- **Automatic updates** start with v1.1.0. StickyNote checks GitHub for a stable release about 15 seconds after launch and every 12 hours thereafter. No account or sync setup is needed. If you approve an update, the app downloads the installer, verifies its size and SHA-256, waits for any active sync, saves your notes, installs and restarts. If the download or verification fails, your current version keeps running.
- **Check for updates** is available in Settings and in the tray menu. You can turn automatic checks off in Settings. The check uses the public GitHub Releases API and sends no note content.
- **Portable edition** users can extract the whole ZIP and run **StickyNote.exe** with the `tools` folder alongside it. Accepting an in-app update switches to the installed edition and leaves the original folder intact. To keep using ZIPs, decline the installer, quit and replace the application folder manually. Both editions include .NET and GitHub CLI. No separate Git installation is required.

The Windows package is unsigned. For manual downloads, compare the output of `Get-FileHash .\StickyNote-Setup.exe -Algorithm SHA256` with the matching .sha256 file on the [release page](https://github.com/lexnewgate/stickynote/releases/latest).

## Write and organize

- Choose from seven note colors. Settings include light, dark and system modes, text size, delete confirmation and launch at Windows sign-in.
- Format text with bold, italic, underline, strikethrough and bullets. Paste text as plain text. Paste an image, drop a file, or select the image button. Click a thumbnail to enlarge it or right-click to copy, save or remove it. Imports are stored as PNG with a maximum dimension of 2,560 pixels.
- Find notes by content, ordered by most recently edited. Window positions, sizes and pinning are local to each PC. The interface follows the Windows display language (Chinese or English).

| Action | Shortcut |
| --- | --- |
| New note / close / delete | Ctrl+N / Ctrl+W / Ctrl+D |
| Show list / focus search / clear search | Ctrl+H / Ctrl+F / Esc |
| Bold / italic / underline / strikethrough | Ctrl+B / Ctrl+I / Ctrl+U / Ctrl+T |
| Bullets / always on top | Ctrl+Shift+L / Ctrl+P |
| Next / previous window | Ctrl+Tab / Ctrl+Shift+Tab |
| Undo / redo / save locally | Ctrl+Z / Ctrl+Y / Ctrl+S |

## Sync with GitHub

1. Open **Notes list → Settings → Connect GitHub**. If GitHub CLI is already signed in, check the account shown. Otherwise, use **Copy and open GitHub** to enter the one-time code at GitHub and approve the GitHub CLI login.
2. Confirm the destination. This uploads all nonempty local notes to **your-account/stickynote-data**. StickyNote creates that private repository if it does not exist. Keep it dedicated to the app. The public source repository contains no user notes.
3. On a second PC, connect the same GitHub account. Open downloaded notes from the list. Use **Sync now** to check immediately, or **Pause sync** to keep working locally.

Changes save locally within about 350 ms. Sync starts after roughly six seconds of inactivity and checks for updates once a minute while the app runs. Before switching PCs, check the last successful sync time in Settings. Unsynced edits stay on disk after you quit.

- The app uses GitHub's Git database API through the [GitHub CLI](https://cli.github.com/). Each batch creates a commit on the default branch, with a non-forced ref update. A conflicting push is retried on the next sync. Concurrent edits to one note produce two copies. If an edit conflicts with a deletion, the edited content survives.
- Credentials are managed by GitHub CLI. Its standard OAuth permissions extend beyond the notes repository. Pausing sync does not sign out of the shared CLI session. An unexpected account, a different repository ID or a public repository stops sync.
- The repository is private. Content is readable by GitHub and anyone with repository access. There is no end-to-end encryption. Deletion leaves a marker and previous Git revisions. Removed images can remain in the assets folder. Avoid storing passwords or other secrets.

## Data and recovery

The local folder is `%LOCALAPPDATA%\StickyNote`. Back up the whole folder with the app closed. It contains `notes.json`, the previous save `notes.json.bak`, and `assets\`. To restore a local backup, quit the app, retain a copy of the current folder, then restore the backup. Cloud revisions may sync again on launch.

Each synced note is a readable `notes/<id>.md` file with a metadata comment, relative image links and a limited HTML subset. Images use `assets/<sha256>.png`. To recover an older version, browse the file's GitHub history and copy its contents into a new note. Arbitrary Markdown edits, renames and manual file deletion are unsupported. This independent app does not import the Microsoft Sticky Notes database or sync through a Microsoft account.

## Build and test

Install the .NET 10 SDK and [Inno Setup 7](https://jrsoftware.org/inno-setup) with Simplified Chinese language support on Windows x64. Run these commands from the repository root.

```powershell
dotnet run --project tests -c Release
.\build.ps1
```

The tests open temporary WPF windows and use a simulated GitHub service. They exercise rich text, persistence, image transfer, conflicts, deletion and privacy checks. The optional `--live` test writes fixture commits to the signed-in account's real private repository. Use a dedicated test account. The build downloads GitHub CLI v2.108.0, verifies its SHA-256 and writes the ZIP and checksum under `artifacts\`.

The build also generates the installer and its checksum. Pass `-Iscc` to specify ISCC.exe or `-ZipOnly` to skip the installer. The default tests also cover version checks and download verification. For future releases, use a vMAJOR.MINOR.PATCH tag and attach StickyNote-Setup.exe before publishing the stable release so existing clients can find it.

[MIT license](LICENSE). The distribution includes separate notices for GitHub CLI and .NET under `licenses\`.
