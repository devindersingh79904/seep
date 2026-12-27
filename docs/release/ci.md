# Automatic release build (GitHub Actions)

`.github/workflows/android-release.yml` runs after every push to `main` that changes the app. It tests, builds and signs the Android App Bundle and sends it to Google Play with a new version. Nothing secret is in the repository: the upload key, its passwords and the Play account live in GitHub Secrets and are used on the build machine only.

**State on 27 Dec 2026:** the tests have passed on GitHub. Build and upload have **never run there**: every secret is set except `UNITY_PASSWORD`, which holds the placeholder `CHANGE_ME`; the check counts that as missing.

## Set up once (owner)

In GitHub: repository, Settings, Secrets and variables, Actions.

| Secret | Value |
|:--|:--|
| `UNITY_LICENSE` | The text of `Unity_lic.ulf`. Unity Hub, Preferences, Licenses, **Add license**, "Get a free personal license", **even when a Personal licence is already listed**: only this step writes the file `C:\ProgramData\Unity\Unity_lic.ulf` |
| `UNITY_EMAIL`, `UNITY_PASSWORD` | The Unity account of that licence |
| `ANDROID_KEYSTORE_BASE64` | The upload key as text: `base64 -w0 seep-upload.jks` (Git Bash) |
| `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | As chosen when the key was made ([release-plan.md](release-plan.md)) |
| `PLAY_SERVICE_ACCOUNT_JSON` | The JSON key of a Google Cloud service account that was invited in the Play Console with the right to release to testing tracks (and to production, if `PLAY_TRACK` is production) |
| `NOTIFY_WEBHOOK_URL` | Optional: a Slack, Discord or Teams webhook that is told about a failure |

| Variable | Value |
|:--|:--|
| `SEEP_SERVER_URL` | The https address of the game server |
| `PLAY_TRACK` | Optional: `internal` (when empty), `alpha` (closed test), `beta` (open test) or `production` (all players) |
| `PLAY_STATUS` | Optional: `completed` (when empty) or `draft`. Google Play takes only `draft` until the app was published for the first time |
| `VERSION_CODE_OFFSET` | Optional, 100 when empty. Raise it only if Google Play already has a higher version code |

Google Play accepts uploads from here only after the **first bundle was uploaded by hand** in the Play Console.

## When it runs

- **By itself:** every push to `main` that changes `Assets`, `Packages`, `ProjectSettings`, the privacy policy or the terms. Several pushes during a build give one more build, of the newest.
- **By hand:** Actions, Android release, Run workflow. Choose a version name, whether to upload, and the update priority.

**Versions count up by themselves.** The version code is 100 + the run number. The version that players see is `VERSION_BASE` in the workflow + the run number, such as 1.1.5. For 1.2 or 2.0 change `VERSION_BASE`. Re-run a failed run only if nothing was uploaded: it keeps its number, and Google Play refuses a version code twice.

**Before a push:** change the texts in `docs/release/whatsnew`; players see them in the store. The server is not released from here: if it changed too, deploy it first.

## What it does

1. Checks that every secret is set and that the server address is https. Only names are printed.
2. Rule tests and server tests, side by side. The screen tests need Unity and run on the PC.
3. Builds in the Unity 6000.7.1f1 Android image with `Seep.Editor.ProjectSetup.BuildCi` and signs with the upload key.
4. Deletes the key from the build machine, checks the signature, and refuses a bundle signed with the debug key. The certificate's fingerprint is written to the run summary: compare it with the upload key in the Play Console.
5. Keeps `seep.aab` as a download for 30 days.
6. Uploads to the chosen track with the texts in `docs/release/whatsnew` and the update priority.
7. On a failure: the log shows the step, GitHub emails whoever started the run, and the webhook is called.

## Update priority and the app

The app asks Google Play for a newer version ([ui-spec.md](../ui-spec.md), "New version"). Priority 0 to 3 is offered with Later; **4 or 5 cannot be skipped**. The priority can only be set here, at upload; the Play Console has no field for it.

## Check a run (SEEP-48 test cases)

- [ ] A run by hand and a run after a push each leave a `seep-<name>-<code>` download
- [ ] `keytool -printcert -jarfile seep.aab` shows the upload key, and the Play Console accepts the file for internal testing
- [ ] Two runs have different version codes
- [ ] With a secret removed, the run fails in "Check that everything needed is set", the email arrives
- [ ] No secret in the repository: `git grep -nIE "BEGIN (RSA|EC|PRIVATE)|storePassword|keyPassword|private_key"` finds nothing
