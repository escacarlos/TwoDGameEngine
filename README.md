# TwoDGameEngine

A 2D action game built with C#, .NET, MonoGame DesktopGL, and `System.Text.Json`.
The solution is kept at the repository root.

## Projects

- `TwoDGameEngine.Core`: platform-independent ECS, components, level loading, events, and simulation.
- `TwoDGameEngine.MonoGame`: MonoGame DesktopGL window, input, rendering, and runtime assets.
- `TwoDGameEngine.Core.Tests`: ECS, level-loading, and gameplay tests.

## Prerequisites

Install:

1. Git.
2. The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the projects target `net10.0`).
3. A graphics-enabled desktop environment and supported graphics drivers.

MonoGame Framework DesktopGL and native runtime packages are restored by NuGet; a separate MonoGame workload/template installation is not required.
Visual Studio or Visual Studio Code is optional.

On Windows, open PowerShell and verify:

```powershell
dotnet --version
git --version
```

## Clone

```powershell
git clone <repository-url>
cd TwoDGameEngine
```

## Restore and build

Run these commands from the repository root:

```powershell
dotnet restore TwoDGameEngine.sln
dotnet build TwoDGameEngine.sln
dotnet test TwoDGameEngine.sln
```

## Run

```powershell
dotnet run --project TwoDGameEngine.MonoGame\TwoDGameEngine.MonoGame.csproj -- assets\levels\level1.json

or

dotnet run --project TwoDGameEngine.MonoGame\TwoDGameEngine.MonoGame.csproj -- level1
```

The project copies `assets\` beside the executable during build. A level path may be absolute or relative to the repository root.

## Controls

- Arrow keys: move (keys may be combined for diagonal movement).
- Space: shoot.
- F1: toggle collider/debug health rendering.
- F2: toggle FPS display.
- F3: toggle unlocked FPS mode.
- 0 or numpad 0: toggle the controls legend.
- Escape: exit.

The controlled vehicle keeps its last movement direction for facing and shooting.
The score is displayed at the top center. Destroying an enemy adds to it; reaching 10 or losing the player produces an end screen and freezes gameplay until Escape is pressed.

## Repository layout

```text
assets/
TwoDGameEngine.Core/
TwoDGameEngine.Core.Tests/
TwoDGameEngine.MonoGame/
TwoDGameEngine.sln
README.md
.gitignore
```
