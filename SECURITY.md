# Security

To report a security issue, open a GitHub issue that describes the problem without exploit details and asks for a private contact, or contact me through my GitHub profile [@AakashMutum](https://github.com/AakashMutum). Please don't publish details until a fix is out.

## What handi does on your PC

* **No network.** No update check, no telemetry, no account.
* **It reads names, dates and small previews** of files in Downloads and Screenshots, and only while an Open dialog is on screen. Files that live only in the cloud are not downloaded for a preview.
* **It never changes a file.** A click types the file's path into the dialog's own name box, reads it back, and presses the dialog's own Open button only if the text matches.
* **No injection, no admin.** It listens for windows with `SetWinEventHook` from its own process and leaves programs that run as administrator alone.
* **One registry value,** `handi` in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, and only while Start with Windows is ticked.
* **A log** called `handi.log` next to the exe when something goes wrong. It has no file names in it.
