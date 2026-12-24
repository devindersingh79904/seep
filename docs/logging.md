# Seep Logging Standard

Every line of the app and the server has this format. `LogLine` in `Core/Logging` builds it; the app writes through `UnityLogger`, the server through `ServerLog`. There is no other logger.

```
[yyyy-MM-dd] [HH:mm:ss.SSS IST] [LEVEL] [correlation-id] [user-id] [File.cs:line] message
```

## Field Spec
| Field | Rule |
|:--|:--|
| date/time | Millisecond precision, zero-padded; timezone explicitly **IST (+05:30)** regardless of device tz — never trust device zone labels in messages. |
| LEVEL | One of `DEBUG INFO WARN ERROR FATAL` (§Levels below), uppercase literal token. |
| correlation-id | 8-char lowercase hex GUID fragment, generated once per match lifecycle at match setup by the UI layer (`App`); identical id stamped on **every** log line for that match. **Online, the app makes a new id for every request** and sends it along; the server logs and returns the same id (online.md section 2). Missing value = literal `[-]`. |
| user-id | The online account number: on the server for every request, in the app for online lines. `[-]` for offline play, which has no account. |
| file:line | `[-]` for lines of the web framework, which name their category in the message. Caller site `[File.cs:line]`; Unity Console lacks native file/line ⇒ use the shared Log facade wrapper capturing caller info; hand-written constant only if tooling fails. |
| missing values | Emit literal `[-]`; bracket pairs are NEVER omitted or left blank. Single-line messages ≤240 chars; stack traces appended under an ERROR/FATAL header line. |

## Levels
| Level | Use |
|:--|:--|
| DEBUG | One line per bid and play |
| INFO | Match started or resumed, deal scored, match over, conceded |
| WARN | Recovered problem: damaged save restored, unreadable match dropped |
| ERROR | Something failed but the game goes on: save not written, card points not 100 |
| FATAL | A broken invariant (game-rules.md section 11) |

Lines never contain a hidden hand. A deck is identified by its seed, and only when the seeded developer mode is on.

## Requests
One line per request on each side: name, status, error code if any, and duration.

```
[INFO] [a1b2c3d4] [5f0c9e1b7a42] [Hub.cs:116] join 404 noRoom 1.2ms
```

Never logged: sign-in keys, login codes, hidden cards, network addresses, names. A request name or correlation id that is not well formed is replaced, so nobody can write into the log.

## Rollover
A new correlation id starts with every match, Play again, Restart, resume and tutorial. The old one ends with the result, a concede or leaving for Home. Deals inside one baazi keep the same id. Lines go to the device log or the server's console; neither stores them itself.

## Examples
```
[2026-12-24] [19:04:11.207 IST] [INFO] [a1b2c3d4] [-] [MatchEngine.cs:127] match started players=4 mode=Baazi houses=Multiple dealer=3
[2026-12-24] [19:09:40.013 IST] [INFO] [a1b2c3d4] [-] [MatchEngine.cs:310] deal 1 scored cards=62-38 seeps=50-0 lead=74
[2026-12-24] [19:10:02.901 IST] [WARN] [-] [-] [FileSaveStore.cs:32] save damaged or missing, restored from backup
```

## QA Grep Hook
`^\[\d{4}-\d{2}-\d{2}\] \[\d{2}:\d{2}:\d{2}\.\d{3} IST\] \[(DEBUG|INFO|WARN|ERROR|FATAL)\] \[([0-9a-f]{8}|-)\] \[[^\[\]]+\] \[([^\]:]+:\d+|-)\] .+`
