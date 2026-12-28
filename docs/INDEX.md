# Docs Index

Read in this order before changing code.

| File | Purpose |
|:--|:--|
| [game-rules.md](game-rules.md) | The rules the code follows: states, moves, examples, scoring, rejection reasons, invariants |
| [research.md](research.md) | Why these rules: sources, differences, open questions, competitors, Play requirements |
| [architecture.md](architecture.md) | Assemblies, core types, saving, layout, what was copied from Bhabhi |
| [online.md](online.md) | Messages, tracing, database, **deployment on EasyPanel**, Facebook and Google login, notifications |
| [logging.md](logging.md) | Log line format and levels |
| [../DESIGN.md](../DESIGN.md) | Colours, type, components, assets and licences |
| [ui-spec.md](ui-spec.md) | Every screen: states and behaviour |
| [qa/rule-coverage.md](qa/rule-coverage.md) | Which test proves which rule |
| [qa/test-results.md](qa/test-results.md) | What was tested, on what, with which numbers, and what was not |
| [qa/regression-checklist.md](qa/regression-checklist.md) | Every bug a player found, checked before each release |
| [privacy-policy.md](privacy-policy.md), [terms.md](terms.md) | Shown in the app and on the server (`/privacy`, `/terms`) |
| [release/release-plan.md](release/release-plan.md) | **Owner steps**, build, checks, rollout |
| [release/ci.md](release/ci.md) | Automatic signed build on GitHub, its secrets, upload to the internal test |
| [release/store-listing.md](release/store-listing.md), [release/play-console-answers.md](release/play-console-answers.md) | Texts and answers for the Play Console |
| [release/monitoring.md](release/monitoring.md) | After the launch |

A rule change updates `game-rules.md`, the texts in `Strings.cs` and the tests in the same ticket.
