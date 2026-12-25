<p align="center">
  <img src="docs/screenshots/strip.png" alt="An Open dialog with handi's strip next to it: six recent files with previews and ages" width="100%">
</p>

<p align="center">
  <a href="https://github.com/AakashMutum/handi/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/AakashMutum/handi/ci.yml?branch=main&label=CI" alt="CI status"></a>
  <a href="https://github.com/AakashMutum/handi/releases/latest"><img src="https://img.shields.io/github/v/release/AakashMutum/handi?label=release&color=0078D4" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 and 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green.svg" alt="MIT license"></a>
</p>

<p align="center">
  <a href="https://github.com/AakashMutum/handi/releases/latest/download/handi.exe"><b>Download for Windows</b></a>
  &nbsp;·&nbsp; <a href="#how-it-works">How it works</a>
  &nbsp;·&nbsp; <a href="#good-to-know">Good to know</a>
  &nbsp;·&nbsp; <a href="CHANGELOG.md">Changelog</a>
</p>

# handi: the file you just saved, one click away

**You take a screenshot, hit upload, and then go digging for it. handi puts your six newest downloads and screenshots right next to the Open dialog. Click one, done.**

## Get it

1. Download [`handi.exe`](https://github.com/AakashMutum/handi/releases/latest/download/handi.exe) and put it anywhere. It's one 46 KB file, no installer, and it runs on the .NET Framework that Windows already has.
2. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. It isn't code-signed.
3. It sits in the tray. Right-click it for **Pause**, **Start with Windows** (off by default) and **Quit**.

The checksum is in `SHA256SUMS.txt` on the [releases page](https://github.com/AakashMutum/handi/releases/latest). To remove it, untick Start with Windows, quit, and delete the exe.

## What was tested

| What | Result |
|---|---|
| 330 Open dialogs in a row, one real mouse click each | the exact file opened **330 of 330** times |
| Dialog on screen to strip on screen | median **31 ms**, 95% within 46 ms |
| Memory over those 330 dialogs | 32.1 MB private after 25, **33.2 MB** after 325, so it levels off |
| Uploads in Chrome and Edge | 6 of 6 each |
| Word, Open and Insert Picture | right file in both |
| Save dialogs, folder pickers, old style dialogs | strip stays away |
| Tray: Pause, Start with Windows, Quit | pass |

On my laptop, Windows 11 build 26300, one screen at 125%, with the scripts in [`tests/`](tests/). Not tested: Firefox, Windows 10, more than one screen.

## How it works

handi listens for new windows. When one turns out to be a standard Open dialog, it lists the newest files in Downloads and Screenshots and puts the strip beside it: right, left, below or above, wherever there is room. A click types the full path into the dialog's own name box, checks that it's really there, and presses Open. The dialog itself is never changed, so you can ignore the strip and carry on as usual.

![The strip lying under a wide dialog](docs/screenshots/below.png)

## Good to know

* If the dialog fills the screen, the strip stays hidden.
* The list follows the file type in the dialog when Windows shows the patterns, like `Pictures (*.png;*.jpg)`. With file extensions hidden in Explorer, browsers only say `Custom Files`, so you get every type.
* Unfinished downloads and hidden files are skipped.
* Programs running as administrator are left alone.
* Apps that draw their own file picker don't get a strip.
* Nothing leaves your PC. There's no network code in it. More in [SECURITY.md](SECURITY.md).

## Similar tools

[Listary](https://www.listary.com/) does a lot more: search everywhere and jumping to folders inside Open and Save dialogs. [QuickSwitch](https://github.com/gepruts/QuickSwitch) jumps the dialog to a folder you already have open. On Mac there's [Default Folder X](https://www.stclairsoft.com/DefaultFolderX/). handi only does the one thing, the newest files as buttons with previews, and nothing to set up.

## Build it

```powershell
git clone https://github.com/AakashMutum/handi.git
cd handi
powershell -ExecutionPolicy Bypass -File build.ps1
dist\unit-tests.exe
```

No SDK needed, it uses the C# compiler that ships with Windows. UI tests and the rest are in [CONTRIBUTING.md](CONTRIBUTING.md).

```
src/     Program (tray), Tracker (one per dialog), OpenDialog, StripForm, RecentFiles, Pictures, Startup
tests/   unit tests, and UI tests that open real dialogs and click
```

## Author

Aakash Singh Mutum ([@AakashMutum](https://github.com/AakashMutum)), VIT Chennai.

## License

MIT. See [LICENSE](LICENSE).
