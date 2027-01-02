# Blurred

A combat racer for Windows. Race bots (easy, normal or hard) or friends, pick up weapons and wreck whoever is in front.

![Downtown](screenshots/01%20Downtown%20Glaswand.png)

## Play

Download `Blurred.zip` from the [latest release](../../releases/latest), unzip it and start `Blurred.exe`. Nothing to install. Press F1 in the game for the controls.

## What's in it

- Eight cars and a motorcycle, each with its own ability
- Turret, rockets, mines, shield, spike strip, oil, shockwave and more
- Wall rides, tunnels you can drive all the way around, drifting, slipstream
- Maps: Downtown, Summit, Canyon, Glacier, Oval, plus a map maker
- Online and LAN races, hosted by one of the players

## Build it yourself

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download). `Play.bat` builds and starts the game, `pack.ps1` makes the ZIP. Pushing a tag like `v1.0` builds a release on GitHub.

Made with C# and [Raylib-cs](https://github.com/raylib-cs/raylib-cs). Sound and music credits are in [sounds/CREDITS.txt](sounds/CREDITS.txt).
