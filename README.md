# Dice Bastion VR

Meta Quest adaptation of **Dice Bastion**, a dice-driven roguelite tower defense game made in Unity and published on [Google Play](https://play.google.com/store/apps/details?id=com.yemregames.dicebastion).

The goal is a VR version that meets the Meta Horizon Store technical requirements (VRC). The battlefield becomes a tabletop diorama in front of the player, the dice are grabbed and thrown with the controllers, and the menus and HUD are rebuilt as world-space UI.

This project is developed during an internship at Trunçgil Teknoloji.

## Status

| Phase | State |
|---|---|
| Baseline: mobile project imported, ads / analytics / notifications removed | 🚧 In progress |
| XR setup (OpenXR + Meta XR SDK), tabletop camera and scale | 🚧 In progress (packages installed) |
| Controller input: dice grab and throw, ray selection | ⏳ Planned |
| World-space UI | ⏳ Planned |
| Performance (72 FPS on Meta Quest 3) and VRC checklist | ⏳ Planned |

See the [implementation plan](IMPLEMENTATION_PLAN.md) for the schedule and the [architecture](docs/architecture.md) for the technical decisions.

## Target platform

| | |
|---|---|
| Device | Meta Quest 3 / 3S |
| Engine | Unity 6000.3.18f1 (Unity 6.3 LTS) |
| Render pipeline | URP |
| XR | OpenXR 1.19.0 + Meta XR Core SDK 210.0.0 |
| Build | Android, IL2CPP, ARM64 |
| Performance target | 72 FPS sustained |

## Architecture (planned)

The existing game logic lives in large MonoBehaviour classes. It will be split step by step into layers, so the rules can be tested without Unity and the VR layer stays thin:

| Layer | Contents |
|---|---|
| `Domain` | Pure C# game rules: dice, damage, economy, progression. No Unity references; covered by NUnit tests. |
| `Application` | Game flow: runs, levels, waves, rewards. |
| `Presentation` | VR input and visuals: controllers, dice interaction, world-space UI. |
| `Infrastructure` | Saving, settings, platform services. |

Each split is a separate `refactor/…` pull request, so the history shows every step.

## Repository layout

```
IMPLEMENTATION_PLAN.md  Scope, schedule, success criteria
docs/architecture.md    Layers and technical decisions
Assets/_Project/        Game content (scripts, scenes, prefabs, UI, audio, VFX)
  Scripts/              Runtime code (assembly: DiceSiege.Runtime, name kept from the mobile project)
  Scenes/               Boot.unity → Main.unity
Packages/               Unity package manifest
ProjectSettings/        Unity project settings
Tools/                  Asset and localization pipelines
```

Unity-generated folders (`Library/`, `Temp/`, `Logs/`, `Build/`), art source files and internal documents are not part of the repository (see `.gitignore`).

## Getting started

1. Install **Unity 6000.3.18f1** with **Android Build Support** (OpenJDK, Android SDK & NDK).
2. Clone the repository and open the folder with Unity Hub. The first import rebuilds the `Library/` folder and takes a while.
3. Open `Assets/_Project/Scenes/Boot.unity` and press Play. The Game view is set to a 1080×1920 portrait resolution until the VR camera is added.

Meta XR SDK setup and Meta Quest build steps will be added with the XR setup phase.

## Workflow

- `main` is protected: changes arrive only through pull requests.
- Branch names: `feat/…`, `fix/…`, `refactor/…`, `chore/…`, `docs/…`, `test/…`
- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/), e.g. `feat(input): add controller ray selection`
- Every pull request uses the template in `.github/` and closes its issue with `Closes #<number>`.
- Before every commit, the changes are checked for secrets (API keys, ad unit IDs, keystore data, personal e-mail).
- Tasks are tracked on a GitHub Projects board (Backlog → Ready → In Progress → Review → Done).
