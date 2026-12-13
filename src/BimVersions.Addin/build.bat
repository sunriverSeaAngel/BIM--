@echo off
rem BIM-Versii 0.2 - build add-in for Revit 2024 with the built-in .NET Framework 4.8 compiler.
rem Everything (including errors) goes to build.log next to this file.
set "HERE=%~dp0"
cd /d "%HERE%" 2>nul
echo [1] start %DATE% %TIME% > "%HERE%build.log"
call :main >> "%HERE%build.log" 2>&1
type "%HERE%build.log"
echo.
pause
exit /b

:main
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "CSC=%FW%\csc.exe"
set "WPF=%FW%\WPF"
set "RVT=C:\Program Files\Autodesk\Revit 2024"
set "ADDINS=%APPDATA%\Autodesk\Revit\Addins\2024"
set "SRC=%HERE%src"
set "DATA=%HERE%data"
set "STAMP=%RANDOM%%RANDOM%"
set "OUT=%ADDINS%\BimVersions\b%STAMP%"
echo [2] script: %HERE%
echo [2] csc:    %CSC%
echo [2] revit:  %RVT%
echo [2] out:    %OUT%
if not exist "%CSC%" goto nocsc
if not exist "%RVT%\RevitAPI.dll" goto norevit
if not exist "%WPF%\PresentationCore.dll" echo [!] WPF not found: %WPF%
if not exist "%OUT%" mkdir "%OUT%"
if not exist "%DATA%" mkdir "%DATA%"
echo [3] compiling...
"%CSC%" /nologo /target:library /codepage:65001 /optimize+ /nowarn:618 /out:"%OUT%\BimVersions.dll" /r:System.Runtime.Serialization.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xaml.dll /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\WindowsBase.dll" /r:"%RVT%\RevitAPI.dll" /r:"%RVT%\RevitAPIUI.dll" /recurse:"%SRC%\Core\*.cs" /recurse:"%SRC%\Addin\Shared\*.cs" /recurse:"%SRC%\Addin\Ui\*.cs" /recurse:"%SRC%\Addin\Revit\*.cs"
if errorlevel 1 goto failed
if not exist "%OUT%\BimVersions.dll" goto failed
echo [4] compiled OK
echo root=%DATA%> "%OUT%\config.txt"
echo ^<?xml version="1.0" encoding="utf-8"?^>> "%ADDINS%\BimVersions.addin"
echo ^<RevitAddIns^>^<AddIn Type="Application"^>^<Name^>BIM-Versii^</Name^>>> "%ADDINS%\BimVersions.addin"
echo ^<Assembly^>%OUT%\BimVersions.dll^</Assembly^>>> "%ADDINS%\BimVersions.addin"
echo ^<AddInId^>6F1C2A4E-8B3D-4E7A-9C51-2D7B0E4A9F13^</AddInId^>^<FullClassName^>BimVersions.Addin.Revit.App^</FullClassName^>>> "%ADDINS%\BimVersions.addin"
echo ^<VendorId^>HSE.MIEM^</VendorId^>^<VendorDescription^>HSE MIEM, MSMT-253^</VendorDescription^>^</AddIn^>^</RevitAddIns^>>> "%ADDINS%\BimVersions.addin"
echo [5] addin file:
type "%ADDINS%\BimVersions.addin"
echo.
echo [OK] Add-in: %OUT%\BimVersions.dll
echo [OK] Storage: %DATA%
echo [OK] Restart Revit 2024 to load the new version.
echo OK %STAMP%> "%HERE%build.result"
exit /b 0

:nocsc
echo [ERROR] csc.exe not found
goto failed
:norevit
echo [ERROR] RevitAPI.dll not found in %RVT%
goto failed
:failed
echo [FAILED]
echo FAILED %STAMP%> "%HERE%build.result"
exit /b 1
