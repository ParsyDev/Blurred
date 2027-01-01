@echo off
title Blurred
cd /d "%~dp0src"
echo Starting Blurred from source...
dotnet build Blurred.csproj -c Release -o bin\play -v q --nologo
if errorlevel 1 (
  echo.
  echo The game could not be built. See the message above.
  echo If the game is already running, close it first.
  pause
  exit /b 1
)
start "" "bin\play\Blurred.exe"
