# Automatic release build (GitHub Actions)

`.github/workflows/android-release.yml` tests, builds and signs the Android App Bundle, and can send it to the internal test track of Google Play. Nothing secret is in the repository: the upload key, its passwords and the Play account live in GitHub Secrets and are used on the build machine only.

**State on 25 Dec 2026:** written and checked as far as possible without the owner's accounts. It has **not run on GitHub yet**: that needs the secrets below, and the file has to be pushed.

## Set up once (owner)

In GitHub: repository, Settings, Secrets and variables, Actions.

| Secret | Value |
|:--|:--|
| `UNITY_LICENSE` | The text of `Unity_lic.ulf`. Unity Hub, Preferences, Licenses, **Add license**, "Get a free personal license", **even when a Personal licence is already listed**: only this step writes the file `C:\ProgramData\Unity\Unity_lic.ulf`. On 25 Dec 2026 this PC showed a Personal licence in the Hub and had no such file |
| `UNITY_EMAIL`, `UNITY_PASSWORD` | The Unity account of that licence |
| `ANDROID_KEYSTORE_BASE64` | The upload key as text: `base64 -w0 seep-upload.jks` (Git Bash) |
| `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | As chosen when the key was made ([release-plan.md](release-plan.md)) |
| `PLAY_SERVICE_ACCOUNT_JSON` | Optional, for the upload: the JSON key of a Google Cloud service account that was invited in the Play Console with the right to release to testing tracks |
| `NOTIFY_WEBHOOK_URL` | Optional: a Slack, Discord or Teams webhook that is told about a failure |

| Variable | Value |
|:--|:--|
| `SEEP_SERVER_URL` | The https address of the game server |
| `VERSION_CODE_OFFSET` | Optional. Set it when Google Play already has a higher version code than the number of runs |
| `PLAY_UPLOAD_ON_TAG` | Optional, `true`: a version tag is also uploaded |

Google Play accepts uploads from here only after the **first bundle was uploaded by hand** in the Play Console.

## Start a build

- **By hand:** Actions, Android release, Run workflow. Choose the version name, whether to upload, and the update priority.
- **By tag:** `git tag v1.0.1 && git push origin v1.0.1`. The tag is the version name.

The version code is the run number of the workflow (plus the offset), so it rises by itself and never repeats. Do not use "Re-run": it keeps the number, and Google Play refuses a version code twice. Start a new run.

## What it does

1. Rule and server tests.
2. Checks that every secret is set and that the server address is https. Only names are printed.
3. Builds in the Unity 6000.7.1f1 Android image with `Seep.Editor.ProjectSetup.BuildCi` and signs with the upload key.
4. Deletes the key from the build machine, checks the signature, and refuses a bundle signed with the debug key. The certificate's fingerprint is written to the run summary: compare it with the upload key in the Play Console.
5. Keeps `seep.aab` as a download for 30 days.
6. If asked: uploads to the internal track with the texts in `docs/release/whatsnew` and the update priority.
7. On a failure: the log shows the step, GitHub emails whoever started the run, and the webhook is called.

## Update priority and the app

The app asks Google Play for a newer version ([ui-spec.md](../ui-spec.md), "New version"). Priority 0 to 3 is offered with Later; **4 or 5 cannot be skipped**. The priority can only be set here, at upload; the Play Console has no field for it.

## Check a run (SEEP-48 test cases)

- [ ] A run by hand and a run by tag each leave a `seep-<name>-<code>` download
- [ ] `keytool -printcert -jarfile seep.aab` shows the upload key, and the Play Console accepts the file for internal testing
- [ ] Two runs have different version codes
- [ ] With a secret removed, the run fails in "Check that everything needed is set", the email arrives
- [ ] No secret in the repository: `git grep -nIE "BEGIN (RSA|EC|PRIVATE)|storePassword|keyPassword|private_key"` finds nothing
