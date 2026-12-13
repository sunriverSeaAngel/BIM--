@echo off
setlocal
rem BIM-Versii: build add-in for Revit 2024 with built-in .NET Framework compiler (no Visual Studio needed)
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "RVT=C:\Program Files\Autodesk\Revit 2024"
set "ADDINS=%APPDATA%\Autodesk\Revit\Addins\2024"
set "OUT=%ADDINS%\BimVersions"

if not exist "%CSC%" (echo [ERROR] csc.exe not found: %CSC% & goto fail)
if not exist "%RVT%\RevitAPI.dll" (echo [ERROR] Revit 2024 not found: %RVT% & goto fail)
if not exist "%OUT%" mkdir "%OUT%"

echo Building BimVersions.dll ...
"%CSC%" /nologo /target:library /codepage:65001 /optimize+ /out:"%OUT%\BimVersions.dll" ^
  /r:System.Runtime.Serialization.dll /r:"%RVT%\RevitAPI.dll" /r:"%RVT%\RevitAPIUI.dll" ^
  "%~dp0src\Core\*.cs" "%~dp0src\Addin\*.cs" > "%~dp0build.log" 2>&1
type "%~dp0build.log"
if errorlevel 1 goto fail
if not exist "%OUT%\BimVersions.dll" goto fail

> "%ADDINS%\BimVersions.addin" (
echo ^<?xml version="1.0" encoding="utf-8"?^>
echo ^<RevitAddIns^>
echo   ^<AddIn Type="Application"^>
echo     ^<Name^>BIM-Versii^</Name^>
echo     ^<Assembly^>%OUT%\BimVersions.dll^</Assembly^>
echo     ^<AddInId^>6F1C2A4E-8B3D-4E7A-9C51-2D7B0E4A9F13^</AddInId^>
echo     ^<FullClassName^>BimVersions.Addin.App^</FullClassName^>
echo     ^<VendorId^>HSE.MIEM^</VendorId^>
echo     ^<VendorDescription^>HSE MIEM, MSMT-253^</VendorDescription^>
echo   ^</AddIn^>
echo ^</RevitAddIns^>
)
echo.
echo [OK] Add-in installed: %ADDINS%\BimVersions.addin
echo Restart Revit 2024: tab "BIM-Versii" will appear on the ribbon.
echo OK> "%~dp0build.result"
pause
exit /b 0

:fail
echo.
echo [FAILED] see build.log
echo FAILED> "%~dp0build.result"
pause
exit /b 1
