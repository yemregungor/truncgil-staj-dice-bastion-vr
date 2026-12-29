# Architecture

How the mobile code base becomes a layered VR project. Scope and schedule are in [`IMPLEMENTATION_PLAN.md`](../IMPLEMENTATION_PLAN.md).

## Starting point: the mobile project

The complete mobile game is in the `mobile-baseline` branch. Almost all of its runtime code is in one assembly, `DiceSiege.Runtime`. Game rules, screens, input and saving call each other directly, for example `Run` ↔ `UI`, `Enemies` ↔ `Run` and `Core` → `UI`.

`main` does not carry this structure. It starts with the project settings and the layers below, and takes systems from `mobile-baseline` one by one (see D1).

Largest scripts:

| Script | Lines | Responsibilities today |
|---|---|---|
| `Run/FtueSystem` | 1,826 | First-launch lessons, tips, missions, briefing |
| `UI/ArenaListScreen` | 1,248 | Level select screen |
| `Run/TrainingSystem` | 1,237 | Training level, its UI and touch lessons |
| `Enemies/EnemyManager` | 1,179 | Spawning, movement, damage, siege, boss strikes |
| `Run/RunController` | 1,148 | Run state, continue, saving, rewards, keyboard input |
| `UI/DraftScreen` | 1,081 | Card selection screen |
| `Fx/SkyStrikes` | 1,052 | Strike effects |
| `Dice/DieThrower` | 931 | Throw, hand, dice states, return flight, loadouts |

## Target layers

```
Presentation ──► Application ──► Domain
Infrastructure ──► Application ──► Domain
```

| Layer | Contents | Unity |
|---|---|---|
| `Domain` | Rules: throw power, steady / wild throws, damage, economy, progression | Not allowed (`noEngineReferences`) |
| `Application` | Flow: run, wave, draft and reward steps; interfaces for input, saving and time | Not allowed |
| `Presentation` | VR rig, controller input, dice view, world-space UI, effects | Allowed |
| `Infrastructure` | Save files, settings, platform services | Allowed |

Rules:

- Dependencies point only toward `Domain`. Assembly definitions enforce this at compile time.
- MonoBehaviours stay thin: they read Unity state, call a rule and show the result.
- One script has one reason to change. New scripts stay under 300 lines.
- No code from `DiceSiege.Runtime` enters `main` unchanged. A script comes in only after its rules, flow and view are separated.
- A thin composition root in the `Boot` scene creates the `Infrastructure` implementations and passes them to the `Application` interfaces. It is the only place that knows every layer.

### Folders and assemblies

```
Assets/_Project/
  Scripts/
    Domain/                     DiceBastion.Domain
    Application/                DiceBastion.Application
    Presentation/               DiceBastion.Presentation
    Infrastructure/             DiceBastion.Infrastructure
    Bootstrap/                  DiceBastion.Bootstrap (composition root)
  Tests/
    Domain/                     DiceBastion.Domain.Tests (EditMode)
```

An assembly is added with the first pull request that needs it; there are no empty layers. The `Application` assembly uses the namespace `DiceBastion.Flow`, because a namespace called `Application` would hide `UnityEngine.Application`.

## Decisions

### D1. Clean main, systems come back split

**Decision (26 December, replaces "gradual layering" of 23 December):** `main` starts clean. The mobile game stays in `mobile-baseline`, and each system enters `main` only after it is split into layers.

| Option | For | Against |
|---|---|---|
| **Clean main (chosen)** | Every file in `main` follows the architecture; small, readable pull requests; no old code waiting to be cleaned up | The game in `main` cannot be played from start to finish until milestone 3; more time in total |
| Gradual layering inside the mobile project | The game stays playable after every pull request | Old and new structure live side by side for months; reviews are hard to follow in a very large repository |
| Rewrite without the mobile code | Full freedom | Throws away tested rules and balance |

The change follows the weekly review with the mentor.

**How a system moves**

1. List its scripts in `mobile-baseline` and what they depend on.
2. Move the rules to `Domain` and write tests that compare them with the mobile formulas.
3. Put the flow in `Application`, behind interfaces for everything outside it.
4. Write the view and input in `Presentation`.
5. Bring only the assets it needs, together with their `.meta` files, so prefab and material links survive.
6. Play test next to the mobile version.

### D2. Scale the player, not the game

**Decision:** The world keeps its size and the VR rig is scaled up, so the battlefield looks like a tabletop model.

The field is 10 × 23.6 units and a die is 1.1 units wide. Physics, enemy speeds and balance are tuned for these sizes; shrinking the world would mean tuning all of them again.

Scaling the rig has a side effect. Gravity in the project is 29.43 units/s². Seen by a larger player it looks weaker, so dice appear to fall in slow motion:

| Rig scale | Field looks like | Die looks like | Fall compared with a real object of that size |
|---|---|---|---|
| 10 | 100 × 236 cm | 11 cm | 1.8 times slower |
| 15 | 67 × 157 cm | 7.3 cm | 2.2 times slower |
| 20 (starting value) | 50 × 118 cm | 5.5 cm | 2.6 times slower |

The scale is one setting on the rig. These three values are compared in the first VR scene, and the final value is recorded here.

The same test also checks what else changes with the rig scale: near clip plane, shadow bias, and the width and reach of the controller ray.

If the dice still feel too slow at the chosen scale, the fallback is a gravity multiplier for the dice only. Launch speed then has to grow with the square root of that multiplier to keep the same throw distance, and impact damage has to be checked again.

### D3. Controller throws use the existing power value

**Decision:** The controller's direction and speed at release are converted to the direction and 0–1 power that the mobile game already uses.

```
Controller release ─► ThrowRequest (die, yaw, power 0–1) ─► throw rules and dice physics
```

- Balance is unchanged. A gentle throw stays "steady" (keeps the top face) and a hard throw stays "wild".
- The Meta XR Core SDK already provides controller pose and velocity.
- The Interaction SDK was considered. Its throwing components apply their own velocity to the object, which would bypass the tuned launch angle, speed range and steady / wild rule. It can still be added later for ray or hand interaction.

### D4. Menus come after the first scene

**Decision:** The first VR scene has no menus. The UI approach is chosen at the start of milestone 4 with a prototype of one screen.

The UI is built with UI Toolkit (38 scripts). Unity 6.2 and later can render UI Toolkit panels in world space, and the XR Interaction Toolkit adds controller support for them. This keeps the existing screens and is the first candidate. The alternative is to rebuild the screens in uGUI.

## First system: dice

The dice are the first system to move, because the first VR scene needs them.

| New part | Layer | Taken from |
|---|---|---|
| `ThrowRules`, `ThrowSettings` | Domain | `ThrowConfig`, `DieThrower`: power curve, speed, spin, steady limit. Already in `main` |
| `ThrowRequest` | Domain | New: die index, yaw and power of one throw |
| `DiceStatus` | Domain | `DieThrower`: frozen, swallowed, stolen, held on table |
| `DiceLoadout` | Domain | `DieThrower`: start faces, permanent and taster faces |
| `DiceHand` | Application | `DieThrower`: slots, dice count, return timing |
| `DieView`, `DieReturnFlight` | Presentation | `DieBody`, `DieThrower`: physics body, return arc, trail, squash |
| `ControllerThrowInput` | Presentation | New: grab, release velocity, aim |

Touch input (`TouchThrowInput`) stays in `mobile-baseline`; the VR version does not use it.

## Order of the next systems

1. Enemies: damage rules (shield, front armor, boss thresholds) in `Domain`, then spawning and movement
2. Castle, waves and the run flow from `RunController`
3. Card draft: offer and placement rules apart from the screen
4. HUD, menus and saving
5. Tutorial: written new for controllers, since the mobile lessons teach touch gestures

## Testing

| Level | What | How |
|---|---|---|
| Unit | `Domain` rules | NUnit, EditMode, no scene |
| Play test | The systems that are in `main`, console clean | After every pull request that changes a scene or its scripts |
| Simulator | Camera, scale, controller input | Meta XR Simulator |
| Device | Throw feel, readability, 72 FPS | Meta Quest with the mentor |

## Open questions

- Final rig scale (D2), after the first VR scene
- World-space UI approach (D4), start of milestone 4
- New package name and product identity, before the first store build
- Meta App ID and entitlement check for the Alpha channel, before milestone 5
