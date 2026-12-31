# Lantern Loop

A tiny online dice game built around one promise: **a player who loses connection mid-roll is paid exactly once.**

Roll, move around a 20-space board and collect coins. The server rolls the dice and owns the result. The Unity client shows it and recovers when the connection fails.

## How the promise is kept

1. The client saves a new request ID on the device **before** sending a roll.
2. The server records the roll and the new balance in one database transaction. A player can use each request ID only once.
3. If the reply is lost, the client sends the **same ID** again. The server returns the first result instead of rolling again.
4. If the app is killed, the ID is still saved, so the next launch finishes that roll first.

## Run the server

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

    dotnet run --project server/LanternLoop.Server

It listens on http://localhost:5080. Check it at http://localhost:5080/health.

## Run the tests

    dotnet test server/LanternLoop.Tests

The server tests start the real server on a free port with a real SQLite file. The rules and recovery tests also run inside Unity, in the Test Runner's Edit Mode tab.

## Set up the Unity client (first time only)

Needs Unity 6000.7.1f1 (Unity 6.7), the version the project is saved in.

1. In Unity Hub, create a project named `client` inside this folder.
2. Open `client/Packages/manifest.json`. Add this line inside `dependencies`:

       "com.dfritcher.lanternloop.core": "file:../../shared/com.dfritcher.lanternloop.core",

   Then add this next to `dependencies`, so Unity shows the package's tests:

       "testables": ["com.dfritcher.lanternloop.core"]

3. Move `unity-starter/LanternLoop` into `client/Assets`, then delete `unity-starter`.
4. In an empty scene, choose **GameObject > UI Toolkit > Panel Renderer**. Set its Source Asset to `GameScreen`.
5. Add the `GameScreen` script to the same object.
6. Start the server, then press Play.

If Unity says insecure connections are not allowed, set **Project Settings > Player > Other Settings > Allow downloads over HTTP** to **Allowed in Development Builds**.

## Layout

| Folder | What it holds |
| --- | --- |
| `shared/` | Rules, API types and recovery logic. Plain C# used by both sides, with tests |
| `server/` | ASP.NET Core server, SQLite storage and tests |
| `client/` | Unity project |

## Known limits

- There are no accounts. Anyone with a player ID can play as that player.
- The `X-Demo-Fault` header lets the client ask for a dropped connection. Set `AllowDemoFaults` to `false` to turn it off.
- On a free host the database can be wiped at any restart. The client then starts a new player.
