# Contributing to handi

Thanks for taking a look. Issues and pull requests are welcome.

## Build and test

Nothing to install, it builds with the C# compiler that comes with Windows (so C# 5 syntax).

```powershell
git clone https://github.com/AakashMutum/handi.git
cd handi
powershell -ExecutionPolicy Bypass -File build.ps1
dist\unit-tests.exe                                              # no windows, safe to run anytime
dist\ui-tests.exe tests\data\files behave dist\handi.exe         # other dialogs, placement, focus
dist\ui-tests.exe tests\data\files clicks dist\handi.exe 60      # real clicks, checks the exact file
dist\ui-tests.exe tests\data\files tray dist\handi.exe           # pause, start with Windows, quit
```

The UI tests move the mouse and cover the main screen, so quit your own handi first and keep your hands off for a minute. They make their own files in `tests\data` and never open yours.

`handi.exe --watch <folder>` (repeat it for more) replaces Downloads and Screenshots.

## Style

* Match the code around it: short methods, few comments, comments that say why.
* No network code.
* No em dashes.
* Every number in the README comes from a test run.
