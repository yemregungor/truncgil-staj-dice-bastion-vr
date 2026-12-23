# Implementation Plan

Dice Bastion VR brings the published mobile game Dice Bastion to Meta Quest. This file covers scope, schedule and success criteria. The technical design is in [`docs/architecture.md`](docs/architecture.md).

## Goal

A Meta Quest build that meets the Meta Horizon Store technical requirements (VRC) and is ready for the Alpha channel after 6 weeks (21 December 2026 – 29 January 2027).

## MVP scope

- [ ] VR project separated from the mobile project: ad, consent and notification code removed; no compile errors, no console warnings
- [ ] OpenXR + Meta XR SDK set up; signed 64-bit APK (under 1 GB) that starts on Meta Quest
- [ ] Battlefield stands in front of the player as a tabletop scene at the right scale; playable seated and standing; view can be re-centered
- [ ] Dice are grabbed and thrown with the controllers; the throw reaches the existing dice logic correctly
- [ ] Every selection and confirmation works with the controller ray
- [ ] Main menu, level select, HUD and result screen are placed in the scene and usable with controllers
- [ ] All levels open in VR; at least one level per planet and every boss played from start to finish on Quest; progress is saved
- [ ] 72 FPS during play on Meta Quest 3, with the measurement report in the repository
- [ ] The game pauses on the menu button and on focus loss (headset removed, system menu opened)
- [ ] VRC checklist checked item by item; Alpha-ready build

## Technology

| Area | Choice |
|---|---|
| Engine | Unity 6000.3.18f1, URP |
| XR | OpenXR 1.19.0, Meta XR Core SDK 210.0.0 |
| Build | Android, IL2CPP, ARM64, min SDK 32, target SDK 34 |
| Tests | Unity Test Framework (NUnit), EditMode first |
| Device testing | Meta XR Simulator daily; Meta Quest with the mentor |

## Starting point

Measured on `main` at `7ad5edd`:

| Metric | Value |
|---|---|
| C# scripts / lines | 198 / 47,257 |
| Scripts over 1,000 lines | 7 |
| Scripts over 500 lines | 28 |
| Runtime assemblies | 1 (`DiceSiege.Runtime`) |
| Automated tests | 0 |

## Schedule

One task is one issue, one branch and one pull request. At most two pull requests per day. Days after week 1 are targets and are adjusted every Friday.

### Week 1 (21–25 December): setup and first VR scene

| Day | Work | State |
|---|---|---|
| 21 Dec | Repository setup, mobile baseline import (`v0.0.0-baseline`), Scrumban board | ✅ |
| 22 Dec | OpenXR and Meta XR Core SDK, Quest build settings | ✅ |
| 23 Dec | Implementation plan and architecture; removal of ad, consent and notification code | 🚧 |
| 24 Dec | VR camera rig and tabletop battlefield, tested in the simulator | ⏳ |
| 25 Dec | Weekly review; first APK if the simulator test passes | ⏳ |

### Week 2 (28–31 December): throwing dice

| Day | Work |
|---|---|
| 28 Dec | Split throw input out of `DieThrower`; throw rules into `Domain` with the first unit tests |
| 29 Dec | Controller grab and throw, mapped to the existing 0–1 power |
| 30 Dec | Aim guide and haptics for controllers |
| 31 Dec | Split the hand, freeze / swallow / steal states and return flight out of `DieThrower` |

1 January is a public holiday.

### Week 3 (4–8 January): playable level

| Day | Work |
|---|---|
| 4 Jan | Re-centering, seated and standing height |
| 5 Jan | World-space UI prototype and decision (see D4 in the architecture) |
| 6 Jan | Controller ray for selection |
| 7 Jan | Damage rules from `EnemyManager` into `Domain`, with tests |
| 8 Jan | One full level from start to finish in VR; weekly review |

### Week 4 (11–15 January): VR interface

| Day | Work |
|---|---|
| 11 Jan | HUD |
| 12 Jan | Draft and shop screens; draft rules split from the screen |
| 13 Jan | Main menu and level select |
| 14 Jan | Result, continue and pause screens |
| 15 Jan | First-launch tutorial for controllers; weekly review |

### Week 5 (18–22 January): performance and stability

| Day | Work |
|---|---|
| 18 Jan | Baseline measurement on Quest |
| 19 Jan | Rendering: draw calls, URP settings, foveated rendering |
| 20 Jan | CPU: enemies, UI, garbage collection |
| 21 Jan | Pause on focus loss; run flow split from `RunController`, with tests |
| 22 Jan | Second measurement and report; weekly review |

### Week 6 (25–29 January): store readiness

| Day | Work |
|---|---|
| 25 Jan | All planets and bosses played on Quest; bug list |
| 26 Jan | Bug fixes |
| 27 Jan | VRC checklist |
| 28 Jan | Alpha build, documentation |
| 29 Jan | Gameplay video, final review |

## Definition of Done

1. No compile errors in the Editor and in the Android player build.
2. No new console warnings during a Boot → Main → level play test.
3. New `Domain` code has unit tests, and all tests pass.
4. README, this plan and the architecture document match the code.
5. The pull request states what was tested and what was not.

## Risks

| Risk | Response |
|---|---|
| No headset on the developer side | Simulator every day; a build for the mentor whenever the feel of the game changes |
| Dice look slow at tabletop scale (see D2 in the architecture) | Compare several scales in the first VR scene before other work depends on one |
| 42 scripts use UI Toolkit | One screen as a prototype before moving the rest |
| The prototype shows that the screens must be rebuilt in uGUI (D4) | Week 4 is limited to the screens needed to play: HUD, draft, main menu, level select and result. The other screens move after the MVP |
| Refactoring breaks a published game's behaviour | Small pull requests, behaviour unchanged, play test after each split |
| 72 FPS on Quest 3 | Measure from the first device build, not only in week 5 |

## Out of scope

Hand tracking, mixed reality passthrough, multiplayer, new game content, and submission to store review.
