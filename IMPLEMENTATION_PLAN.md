# Implementation Plan

Dice Bastion VR brings the published mobile game Dice Bastion to Meta Quest. This file covers scope, schedule and success criteria. The technical design is in [`docs/architecture.md`](docs/architecture.md).

## Goal

A Meta Quest build that meets the Meta Horizon Store technical requirements (VRC) and is ready for the Alpha channel by 19 February 2027.

The first plan aimed for 29 January. On 26 December the project changed course: `main` starts clean and the game systems come back one by one, already split into layers (see D1 in the architecture). This takes longer than changing the mobile project in place, so the dates moved.

## MVP scope

- [ ] VR project separated from the mobile project: `main` holds only layered code and the assets it uses; no compile errors, no console warnings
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

The complete mobile game is kept in the `mobile-baseline` branch and is not changed. Measured there:

| Metric | Value |
|---|---|
| Runtime scripts over 1,000 lines | 7 |
| Runtime assemblies | 2 (`DiceSiege.Runtime` and the new `DiceBastion.Domain`) |
| Runtime scripts | 184 |
| Test cases | 33, all for the throw rules |

`main` starts with the Unity and XR settings, the packages, the throw rules and their tests.

## Milestones

Each milestone is a GitHub milestone; its issues and pull requests are linked to it.

| # | Milestone | Due | Done when |
|---|---|---|---|
| 1 | Clean project base | 31 December | `main` is clean, opens in Unity without errors, and the tests pass in the Test Runner |
| 2 | First VR scene and dice throwing | 8 January | The battlefield stands on a table in VR and dice are thrown with the controllers; first Quest build |
| 3 | One level from start to finish | 22 January | Enemies, castle, waves, card draft and result work together in one level |
| 4 | VR menus | 5 February | Main menu, level select, HUD and result are usable with the controllers; progress is saved |
| 5 | Performance and Alpha | 19 February | All planets and bosses are in, 72 FPS on Quest 3, VRC checklist complete |

## Schedule

One task is one issue, one branch and one pull request, with at most two pull requests per day. Dates are targets and are checked in the weekly review.

| Week | Work |
|---|---|
| 29–31 Dec | Clean `main`, new plan; throw request and damage rules in `Domain` with tests; project check in Unity |
| 4–8 Jan | VR camera rig and tabletop battlefield, scale comparison; dice body, hand and return flight; controller grab and throw; first Quest build |
| 11–15 Jan | Enemies: spawning, movement and damage; castle; first wave |
| 18–22 Jan | Wave flow, card draft rules, win and lose; one full level |
| 25–29 Jan | UI prototype and decision (D4 in the architecture), HUD, card draft screen |
| 1–5 Feb | Main menu, level select, result and pause screens, saving |
| 8–12 Feb | Remaining planets and bosses; first performance measurement on Quest |
| 15–19 Feb | Performance fixes, pause on focus loss, VRC checklist, Alpha build |

1 January is a public holiday.

A Quest build is made only when there is something new to play: at the end of milestone 2 and of each later milestone. Between builds, work is checked in the Editor and the Meta XR Simulator.

## Definition of Done

1. No compile errors in the Editor and in the Android player build.
2. No new console warnings during a play test of the systems that are in `main`.
3. New `Domain` code has unit tests, and all tests pass.
4. README, this plan and the architecture document match the code.
5. The pull request states what was tested and what was not.

## Risks

| Risk | Response |
|---|---|
| No headset on the developer side | Simulator during development; a build for the mentor at the end of each milestone |
| `main` cannot be played from start to finish until milestone 3 | The complete mobile game stays in `mobile-baseline` as the reference; every step in between can be tried on its own |
| Mobile scripts depend on each other, so moving one pulls in others | Interfaces cut the links; a system moves only with the parts the next milestone needs |
| Dice look slow at tabletop scale (see D2 in the architecture) | Compare several scales in the first VR scene before other work depends on one |
| 38 mobile scripts use UI Toolkit | One screen as a prototype before moving the rest |
| The prototype shows that the screens must be rebuilt in uGUI (D4) | Milestone 4 is limited to the screens needed to play: HUD, draft, main menu, level select and result. The other screens move after the MVP |
| A moved system behaves differently from the published game | Rules are tested against the mobile formulas; play test side by side with `mobile-baseline` |
| 72 FPS on Quest 3 | Measure from the first device build, not only in the last milestone |

## Out of scope

Hand tracking, mixed reality passthrough, multiplayer, new game content, and submission to store review.
