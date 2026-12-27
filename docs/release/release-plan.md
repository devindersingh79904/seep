# Release plan

## Owner steps
Everything marked here needs the owner's accounts, money or signature.

1. **Decide:** package ID (`com.devinderpanesar.seep`, cannot change after the first upload), the under-9 rule, audience 18+.
2. **Repository:** done, `devindersingh79904/seep` (public on 27 Dec 2026: everybody can read the code).
3. **Server:** domain, EasyPanel service, volume and settings as in [online.md](../online.md) section 4.
4. **Facebook and Google login (optional):** ID and secret of each in EasyPanel only ([online.md](../online.md) section 5).
   **Terms and privacy policy:** let a lawyer read [terms.md](../terms.md) and [privacy-policy.md](../privacy-policy.md). They are drafts by the developer, not legal advice.
5. **Notifications (optional):** Firebase project, six values in EasyPanel ([online.md](../online.md) section 6).
6. **Upload key:** create it with the command below, keep two copies outside the project.
7. **Play Console:** create the app, paste the [listing](store-listing.md), the [answers](play-console-answers.md) and the pictures.
8. **Test:** personal developer accounts created after November 2023 need a closed test with at least 12 testers for 14 days without a break before production. Check the current rule in the Console.
9. **Roll out** in stages.

```
keytool -genkeypair -v -keystore seep-upload.jks -alias seep -keyalg RSA -keysize 4096 -validity 10000
```

## Build

1. `.env`: `SEEP_SERVER_URL=https://your-domain`, `SEEP_VERSION_CODE` one higher than the last upload.
2. Set `SEEP_KEYSTORE`, `SEEP_KEYSTORE_PASSWORD`, `SEEP_KEY_ALIAS`, `SEEP_KEY_PASSWORD` in the terminal only.
3. Unity: **Seep > Build Android App Bundle**. It makes `Builds/seep.aab` and refuses an unencrypted server.

The same build runs on GitHub without this PC: [ci.md](ci.md).

## Check before every upload

- [ ] Core, server and screen tests pass
- [ ] Installed on a real phone: solo, pass and play, online with a second phone
- [ ] Airplane mode: solo works, online explains the missing connection
- [ ] Update over the previous version keeps score and unfinished game
- [ ] `https://your-domain/health`, `/privacy`, `/terms` and `/delete` open
- [ ] In-app update, with two versions on the internal track: the older one offers the newer one, Later keeps quiet for three days, Update now loads it during play and restarts; a version uploaded with priority 5 cannot be skipped
- [ ] Android app has only INTERNET, ACCESS_NETWORK_STATE, VIBRATE, POST_NOTIFICATIONS, WAKE_LOCK and the Firebase receive permission

## Test and rollout

| Step | Who | Go on when |
|:--|:--|:--|
| Internal test | Owner and family, 2 to 3 days | No crash, one full online baazi |
| Closed test | At least 12 testers, 14 days | Crash-free over 99.5%, no open serious bug |
| Production 10% | 2 days | Crash-free over 99.5%, no coin fault in the server log |
| 50%, then 100% | 2 days each | Same |

**Stop the rollout** on a crash rate over 1.1%, a wrong coin balance, or a match that cannot be finished. Then fix, raise the version code and upload again. Google Play cannot go back to an older version code.
