@echo off
setlocal EnableDelayedExpansion
rem BIM-Versii 0.2: build add-in for Revit 2024 with the built-in .NET Framework 4.8 compiler (no Visual Studio needed)
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "CSC=%FW%\csc.exe"
set "WPF=%FW%\WPF"
set "RVT=C:\Program Files\Autodesk\Revit 2024"
set "ADDINS=%APPDATA%\Autodesk\Revit\Addins\2024"
set "SRC=%~dp0src"
set "DATA=%~dp0data"
for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set "STAMP=%%i"
set "OUT=%ADDINS%\BimVersions\build_%STAMP%"

if not exist "%CSC%" (echo [ERROR] csc.exe not found: %CSC% & goto fail)
if not exist "%RVT%\RevitAPI.dll" (echo [ERROR] Revit 2024 not found: %RVT% & goto fail)
if not exist "%OUT%" mkdir "%OUT%"
if not exist "%DATA%" mkdir "%DATA%"

echo Building BimVersions.dll into %OUT% ...
"%CSC%" /nologo /target:library /codepage:65001 /optimize+ /nowarn:618 /out:"%OUT%\BimVersions.dll" ^
  /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xaml.dll ^
  /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\WindowsBase.dll" ^
  /r:"%RVT%\RevitAPI.dll" /r:"%RVT%\RevitAPIUI.dll" ^
  "%SRC%\Core\*.cs" "%SRC%\Addin\Shared\*.cs" "%SRC%\Addin\Ui\*.cs" "%SRC%\Addin\Revit\*.cs" > "%~dp0build.log" 2>&1
set ERR=%errorlevel%
type "%~dp0build.log"
if not "%ERR%"=="0" goto fail
if not exist "%OUT%\BimVersions.dll" goto fail

rem storage root: shared folder next to this script
> "%OUT%\config.txt" echo root=%DATA%

> "%ADDINS%\BimVersions.addin" (
echo ^<?xml version="1.0" encoding="utf-8"?^>
echo ^<RevitAddIns^>
echo   ^<AddIn Type="Application"^>
echo     ^<Name^>BIM-Versii^</Name^>
echo     ^<Assembly^>%OUT%\BimVersions.dll^</Assembly^>
echo     ^<AddInId^>6F1C2A4E-8B3D-4E7A-9C51-2D7B0E4A9F13^</AddInId^>
echo     ^<FullClassName^>BimVersions.Addin.Revit.App^</FullClassName^>
echo     ^<VendorId^>HSE.MIEM^</VendorId^>
echo     ^<VendorDescription^>HSE MIEM, MSMT-253^</VendorDescription^>
echo   ^</AddIn^>
echo ^</RevitAddIns^>
)

rem remove older builds that are not locked by a running Revit
for /d %%d in ("%ADDINS%\BimVersions\build_*") do if /i not "%%~fd"=="%OUT%" rd /s /q "%%d" 2>nul
if exist "%ADDINS%\BimVersions\BimVersions.dll" del /q "%ADDINS%\BimVersions\BimVersions.dll" 2>nul

echo.
echo [OK] Add-in: %OUT%\BimVersions.dll
echo [OK] Storage: %DATA%
echo Restart Revit 2024 to load the new version (tab "BIM-Versii").
> "%~dp0build.result" echo OK %STAMP%
pause
exit /b 0

:fail
echo.
echo [FAILED] see build.log
> "%~dp0build.result" echo FAILED %STAMP%
pause
exit /b 1
