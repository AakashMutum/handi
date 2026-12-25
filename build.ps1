# Builds dist\handi.exe and the tests with the compiler that comes with Windows.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
[void][IO.Directory]::CreateDirectory("$root\dist")
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common = '/nologo', '/optimize+', '/debug-', '/warn:4', '/warnaserror+', '/platform:anycpu', "/win32manifest:$root\src\app.manifest", '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll'
& $csc $common /target:winexe "/win32icon:$root\src\handi.ico" "/resource:$root\src\handi.ico,handi.ico" "/out:$root\dist\handi.exe" "$root\src\*.cs"
if ($LASTEXITCODE) { exit 1 }
& $csc $common /target:exe /main:UnitTests "/out:$root\dist\unit-tests.exe" "$root\src\*.cs" "$root\tests\UnitTests.cs"
if ($LASTEXITCODE) { exit 1 }
& $csc $common /target:exe "/out:$root\dist\ui-tests.exe" "$root\tests\UiTests.cs"
exit $LASTEXITCODE
