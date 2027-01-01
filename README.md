# Courtside — Tennis Motion Capture System

Developed at Penn State Behrend by developers

## Project Layout

- `src/Courtside.App` — Windows MAUI Blazor Hybrid desktop host (startup project)
- `src/Courtside.Lib` — Shared application library (UI components, services, sensors, video, image processing, database)
- `tests/Courtside.Tests` — xUnit + bUnit test suite

## Running the App

### Visual Studio
1. Open `SeniorDesign.slnx`.
2. Set **`Courtside.App`** (`src/Courtside.App`) as the startup project.
3. Select **Windows Machine** and press **F5**.

### Command Line
```powershell
dotnet build src/Courtside.App/Courtside.App.csproj -f net10.0-windows10.0.19041.0
dotnet run --project src/Courtside.App/Courtside.App.csproj -f net10.0-windows10.0.19041.0
```

## Running Tests

```powershell
dotnet test tests/Courtside.Tests/Courtside.Tests.csproj
```