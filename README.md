# Seep

The Indian card game Seep (Sweep, Sip) for Android: solo against bots, pass and play on one phone, and online with rooms and free coins. Unity 6 app, C# game server, one shared rules library.

| Folder | Content |
|:--|:--|
| `Assets/Seep/Core` | Rules, bots, sessions, online protocol. Plain C#, no Unity |
| `Assets/Seep/UI` and others | Screens, sound, vibration, saving |
| `server/Seep.Server` | Game server (ASP.NET Core, SQLite), `server/Dockerfile` |
| `tests`, `Assets/Seep/PlayTests` | Rule and server tests, screen tests |
| `docs` | Start with [docs/INDEX.md](docs/INDEX.md) |

## Commands

```
dotnet test tests/Seep.Core.Tests -c Release      rules and bots
dotnet test tests/Seep.Server.Tests               server
dotnet run --project server/Seep.Server           server on this computer
docker build -f server/Dockerfile -t seep-server .
```

App: open the folder with Unity 6000.7.1f1, then **Seep > Set up project** once and **Seep > Build Android APK (test)**. Settings: copy `.env.example` to `.env`.

- Deploy the server: [docs/online.md](docs/online.md) section 4
- Release the app: [docs/release/release-plan.md](docs/release/release-plan.md)
- Test results: [docs/qa/test-results.md](docs/qa/test-results.md)
