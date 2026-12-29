@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo Requires 64-bit Windows with .NET Framework 4.8.
  popd
  exit /b 1
)
if not exist bin mkdir bin
set SOURCES=src\DesktopZones.cs src\DesktopSearch.cs src\ZoneLayout.cs src\ZoneView.cs src\ZoneDrag.cs src\ZoneFiles.cs src\ZoneRecycle.cs src\Preferences.cs src\SettingsView.cs
set OPT=/nologo /codepage:65001 /optimize+ /platform:x64 /win32manifest:src\DesktopZones.manifest
set REF=/lib:"%FX%\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Xml.Linq.dll,Microsoft.CSharp.dll,System.Data.dll
"%FX%\csc.exe" %OPT% %REF% /target:winexe /out:bin\DesktopZones.exe %SOURCES%
if errorlevel 1 goto fail
if /i "%~1"=="test" (
  "%FX%\csc.exe" %OPT% %REF% /define:TESTS /main:TestRun /target:exe /out:bin\Tests.exe %SOURCES% tests\Smoke.cs tests\Features.cs
  if errorlevel 1 goto fail
  bin\Tests.exe %2
  if errorlevel 1 goto fail
)
popd
exit /b 0
:fail
popd
exit /b 1
