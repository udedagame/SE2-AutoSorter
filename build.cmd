@echo off
rem Double-click: build Release + rule tests + dist\AutoSorter_v<version>.zip, then install into D:\SE2Mods\AutoSorter.
rem Close Space Engineers 2 first. Log: build-log.txt
cd /d "%~dp0"
set "DOTNET=dotnet"
set "INSTALL=D:\SE2Mods\AutoSorter"
rem Prefer the local SDK: the system "dotnet" on this PC is a runtime without an SDK.
if exist "%USERPROFILE%\Documents\Codex\2026-11-01\space-engineers\work\dotnet\dotnet.exe" set "DOTNET=%USERPROFILE%\Documents\Codex\2026-11-01\space-engineers\work\dotnet\dotnet.exe"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0package.ps1" -Dotnet "%DOTNET%" > build-log.txt 2>&1
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (echo BUILD FAILED>> build-log.txt& exit /b 1)
if not exist "%INSTALL%\" (echo Install folder %INSTALL% not found - use the zip in dist.>> build-log.txt& exit /b 0)
set "BIN=%~dp0bin\Release"
copy /Y "%BIN%\AutoSorter.dll" "%INSTALL%\" >nul && copy /Y "%BIN%\0Harmony.dll" "%INSTALL%\" >nul && copy /Y "%~dp0tools\launch.cmd" "%INSTALL%\" >nul && copy /Y "%~dp0tools\launch.ps1" "%INSTALL%\" >nul && copy /Y "%~dp0tools\find-game.ps1" "%INSTALL%\" >nul && copy /Y "%~dp0tools\0Harmony-LICENSE.txt" "%INSTALL%\" >nul && copy /Y "%~dp0dist\stage\built-for.txt" "%INSTALL%\" >nul
if errorlevel 1 (echo INSTALL FAILED: close Space Engineers 2 and run build.cmd again.>> build-log.txt) else (echo INSTALLED to %INSTALL%>> build-log.txt)
