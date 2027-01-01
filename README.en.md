# StickyNote

[简体中文](README.md) · [Windows x64 installer](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-Setup.exe) · [Portable ZIP](https://github.com/lexnewgate/stickynote/releases/latest/download/StickyNote-win-x64.zip)

I like how easy it is to jot something down in Windows Sticky Notes and leave it on my desktop. I also wanted to keep my notes in my own GitHub repository, so I could recover an earlier draft or read my notes even if I switched apps. That's why I built StickyNote.

## What's different from Windows Sticky Notes?

- **Sync to your own GitHub account.** [Windows Sticky Notes](https://support.microsoft.com/en-us/windows/apps/stickynotes/get-started-with-sticky-notes) syncs through a Microsoft account. StickyNote keeps your notes on your PC until you connect GitHub. Each synced note gets its own Markdown file in your private repository. Open the file's history on GitHub to find an earlier version.
- **Give a note a title.** Click **Add title** at the top of a note, type a title, and press Enter to keep writing in the body. In the list, hover over a note and click beside the timestamp to edit its title. Titles are optional, searchable, and sync with the rest of the note when you connect GitHub.
- **Keep a note on top.** Choose **… → Always on top** in the upper-right corner of a note to keep it visible while you work in another app.

The two apps keep separate notes. StickyNote doesn't automatically import your existing Windows Sticky Notes.

## How do I connect GitHub?

If you only need local notes, skip this step. To sync, all you need is a GitHub account. There's no need to install Git or create a repository yourself.

1. Press **Ctrl+H** to open the notes list. Select **Settings → Connect GitHub** in the upper-right corner.
2. If you see a one-time code, select **Copy and open GitHub**, paste the code in your browser and authorize GitHub CLI. If you're already signed in, check the account in the confirmation dialog.
3. Confirm that the destination is **your-account/stickynote-data**. StickyNote creates this private repository if needed and uploads all nonempty local notes and their images.
4. Connect **the same GitHub account** on your other PC. Your notes will appear in the list. Sync runs automatically, or you can select **Sync now** in Settings.

Keep the repository private. Earlier versions of deleted notes may remain in Git history.
