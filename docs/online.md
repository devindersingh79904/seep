# Online play: protocol, server and deployment

The server (`server/Seep.Server`, C#, .NET 10) deals the cards, checks every move with the same `Seep.Core` rules as the app and keeps the coins. The app only shows what it is sent. Solo and pass and play need no server.

## 1. Messages

One WebSocket, `/play`, JSON text messages. Only `Core/Online/Envelope.cs` knows this shape.

| Kind | Shape |
|:--|:--|
| Request (app) | `{"id": 7, "action": "join", "correlationId": "a1b2c3d4", "data": {"code": "K7M4QX"}}` |
| Response | `{"id": 7, "status": 200, "correlationId": "a1b2c3d4", "data": {...}, "error": null}` |
| Refused | `{"id": 7, "status": 404, "correlationId": "a1b2c3d4", "data": {...}, "error": {"code": "noRoom", "message": "There is no such room."}}` |
| Event (server) | `{"event": "game", "correlationId": "a1b2c3d4", "data": {...}}` |

- **status** follows HTTP: 200, 400, 401, 402 (too few coins), 403, 404, 409 (does not fit the current state), 410, 422 (against the card rules), 426 (app too old), 429, 500, 503.
- The app translates `error.code`; `error.message` is English and meant for developers.
- **Lists** (`history`) carry `"items": [...]` and `"pagination": {"limit": 20, "next": "older:812", "previous": null}`. Send `next` or `previous` back as `cursor`. Null means there is no such page.

| Actions | |
|:--|:--|
| Account | `hello`, `profile`, `daily`, `refill`, `history`, `login`, `loginCode`, `pushToken`, `delete` |
| Room | `quick`, `create`, `join`, `seat`, `bot`, `ready`, `start`, `leave` |
| Match | `act` (bid, move, next deal, concede) |
| People | `say`, `block`, `unblock`, `report` |

- **`say`** carries only the name of a ready-made message (`TableTalk`); every phone shows it in its own language. Messages and faces together: 3 in 10 seconds per account, also after reconnecting (`Economy:TalkBurst`, `TalkSeconds`). The next one is refused with `tooMany` and `wait` in seconds. The same message again within a moment is dropped quietly.
- **`start`** with `"fill": true` puts bots on the free seats, if the table allows bots.
- **`report`** is kept once per person, reason and game, with the last ready-made messages of the reported player as context.

Events: `room`, `game`, `said`, `closed`, `signedOut`.

## 2. Following one request

The app makes the correlation ID, writes a log line, and sends the ID along. The server writes one line with the same ID and returns it. Search both logs for the ID.

```
app     [2026-12-24] [19:04:11.291 IST] [WARN] [a1b2c3d4] [5f0c...] [App.cs:262] join 404 noRoom 84ms
server  [2026-12-24] [19:04:11.250 IST] [INFO] [a1b2c3d4] [5f0c...] [Hub.cs:116] join 404 noRoom 1.2ms
```

Format: [logging.md](logging.md). `ServerLog` is the only logger of the server; the lines of the web framework go through it as well.

## 3. Database

SQLite, one file, created on the first start. No separate database service. A copy is written every day to `BackupFolder`; the newest 14 are kept.

This allows **one server instance only**. Two at once would each hold different rooms.

## 4. Deploy on EasyPanel

1. Put the project in a Git repository that EasyPanel can read.
2. Create a project, then add an **App** service, for example `seep`.
3. **Source:** the repository and branch. **Build path** `/`. It must be the main folder, because the build also needs `Assets/Seep/Core`.
4. **Build:** choose **Dockerfile**, file `server/Dockerfile`.
5. **Environment:**

```
SEEP_Server__PublicUrl=https://play.example.com
SEEP_Server__BehindProxy=true
SEEP_Logins__facebook__ClientId=
SEEP_Logins__facebook__ClientSecret=
SEEP_Logins__google__ClientId=
SEEP_Logins__google__ClientSecret=
# Notifications, see section 6. Leave out to run without them.
SEEP_Push__ProjectId=
SEEP_Push__ClientEmail=
SEEP_Push__PrivateKey=
SEEP_Push__AppId=
SEEP_Push__ApiKey=
SEEP_Push__SenderId=
```

6. **Mounts:** add a **volume**, for example `seep-data`, at `/data`. Without it every deployment deletes all accounts and coins.
7. **Domains:** your domain with HTTPS, target port **8080**. WebSockets use the same address.
8. **Deploy settings:** replicas **1**, zero-downtime **off**, so that two versions never use the database at the same time.
9. Deploy, then open `https://your-domain/health`. It answers `{"id":0,"status":200,...}`.
10. In the Unity project set `SEEP_SERVER_URL=https://your-domain` in `.env` and build the app.

A new deployment interrupts running matches for a few seconds. They are stored after every move and go on when the phones reconnect.

`BehindProxy=true` is only right behind EasyPanel's proxy or another one. Do not publish port 8080 directly at the same time: anybody could then fake their address.

**Copy the backups off the server.** `/data/backups` is on the same disk as the database.

Without EasyPanel: `server/docker-compose.yml` starts the same image with its own HTTPS proxy.

## 5. Facebook and Google login

The app shows only the logins whose two values are set. Without any, everybody plays as a guest. No new app version is needed to switch one on.

**Facebook:** create an app at developers.facebook.com, add Facebook Login and enter:

| Field | Value |
|:--|:--|
| Valid OAuth redirect URI | `https://your-domain/auth/facebook/callback` |
| Privacy policy | `https://your-domain/privacy` |
| Data deletion callback | `https://your-domain/facebook/delete` |
| Terms of service | `https://your-domain/terms` |

**Google:** in console.cloud.google.com set up the consent screen (scopes `openid` and `profile`, the same privacy and terms addresses), then create an OAuth client of the type **Web application** with the redirect URI `https://your-domain/auth/google/callback`.

## 6. Notifications

A player who leaves the app during an online match gets one notification when it is their turn. The app can switch this off in Settings. The server sends only a signal; the phone shows its own text in the player's language.

1. Create a project at console.firebase.google.com and add an Android app with the package ID of the game. No `google-services.json` is needed in the project.
2. **Project settings > General:** `ProjectId`, `AppId` ("App ID") and `ApiKey` ("Web API key"). **Cloud Messaging:** `SenderId`.
3. **Project settings > Service accounts > Generate new private key.** From that file, `client_email` is `ClientEmail` and `private_key` is `PrivateKey`, as one line with its `\n`.
4. Enter the six values in EasyPanel and deploy. The app gets the public ones from the server, so it needs no new version.

The private key belongs in EasyPanel only, never in the repository.

## 7. Coins and limits

Amounts are in `server/Seep.Server/economy.json`; times and limits are in `ServerOptions` and can be set as `SEEP_Server__Name`. `GuestsPerHourAndAddress` (300) is not tight on purpose: mobile networks put many phones behind one address.

A quick table is for one match; afterwards everybody is back in the lobby. In a room with friends, somebody gone for 3 minutes between matches loses the seat (`LobbyAwaySeconds`).

Every coin movement is a ledger row with a unique key, in the same transaction as the balance.
