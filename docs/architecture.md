# Architecture

How the mobile code base becomes a layered VR project. Scope and schedule are in [`IMPLEMENTATION_PLAN.md`](../IMPLEMENTATION_PLAN.md).

## Current state

All 198 runtime scripts are in one assembly, `DiceSiege.Runtime`. Game rules, screens, input and saving call each other directly, for example `Run` ↔ `UI`, `Enemies` ↔ `Run` and `Core` → `UI`. Only 10 files do not use UnityEngine. The assembly therefore cannot be cut into layers in one step: the cycles have to be removed first.

Largest scripts:

| Script | Lines | Responsibilities today |
|---|---|---|
| `Run/FtueSystem` | 1,849 | First-launch lessons, tips, missions, briefing |
| `Run/RunController` | 1,272 | Run state, continue, saving, rewards, ad calls, keyboard input |
| `Run/TrainingSystem` | 1,255 | Training level, its UI and touch lessons |
| `UI/ArenaListScreen` | 1,248 | Level select screen |
| `Enemies/EnemyManager` | 1,179 | Spawning, movement, damage, siege, boss strikes |
| `UI/DraftScreen` | 1,127 | Card selection screen |
| `Fx/SkyStrikes` | 1,052 | Strike effects |
| `Dice/DieThrower` | 985 | Touch input, throw, hand, dice states, return flight, loadouts |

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
- `DiceSiege.Runtime` may use `Domain` and `Application`. It must not reference VR code; `Presentation` may reference `DiceSiege.Runtime`, never the other way round.
- A thin composition root in the `Boot` scene creates the `Infrastructure` implementations and passes them to the `Application` interfaces. It is the only place that knows every layer.

### Folders and assemblies

```
Assets/_Project/
  Scripts/                      DiceSiege.Runtime (existing code, shrinks over time)
  VR/
    Domain/                     DiceBastion.Domain
    Application/                DiceBastion.Application
    Presentation/               DiceBastion.Presentation
    Infrastructure/             DiceBastion.Infrastructure
    Bootstrap/                  DiceBastion.Bootstrap (composition root)
    Tests/                      DiceBastion.Domain.Tests (EditMode)
```

An assembly is added with the first pull request that needs it; there are no empty layers. The `Application` assembly uses the namespace `DiceBastion.Flow`, because a namespace called `Application` would hide `UnityEngine.Application`.

## Decisions

### D1. Gradual layering

**Decision:** New code starts in the right layer. Existing code moves when a VR task touches it.

| Option | For | Against |
|---|---|---|
| **Gradual (chosen)** | The game stays playable after every pull request; small reviews | Old and new structure live side by side for some time |
| Split everything first | Clean result early | Weeks without a visible VR result; high risk of breaking a published game |
| Only move files into folders | Fast | Rules stay untestable and the cycles remain |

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

**Decision:** The controller's direction and speed at release are converted to the direction and 0–1 power that `DieThrower` already uses.

```
Touch drag ─────────┐
                    ├─► ThrowRequest (die, yaw, power 0–1) ─► existing throw and dice physics
Controller release ─┘
```

- Balance is unchanged. A gentle throw stays "steady" (keeps the top face) and a hard throw stays "wild".
- The Meta XR Core SDK already provides controller pose and velocity.
- The Interaction SDK was considered. Its throwing components apply their own velocity to the object, which would bypass the tuned launch angle, speed range and steady / wild rule. It can still be added later for ray or hand interaction.

### D4. Menus come after the first scene

**Decision:** The first VR scene has no menus. The UI approach is chosen in week 3 with a prototype of one screen.

The UI is built with UI Toolkit (42 scripts). Unity 6.2 and later can render UI Toolkit panels in world space, and the XR Interaction Toolkit adds controller support for them. This keeps the existing screens and is the first candidate. The alternative is to rebuild the screens in uGUI.

## First split: `DieThrower`

`DieThrower` is the only gameplay script that reads touch input for throwing, so it is the entry point for VR.

| New part | Layer | Taken from `DieThrower` |
|---|---|---|
| `ThrowRules` | Domain | Power curve, steady limit, steady / wild decision |
| `ThrowRequest` | Domain | Die index, yaw and power of one throw |
| `TouchThrowInput` | Existing code | Mouse / touch drag, aim direction, die picking |
| `ControllerThrowInput` | Presentation | New: grab, release velocity, aim |
| `DiceHand` | Existing code, later Application | Slots, dice count, return timing |
| `DiceStatus` | Existing code, later Domain | Frozen, swallowed, stolen, held on table |
| `DieReturnFlight` | Existing code | Return arc, trail, squash |
| `DiceLoadout` | Existing code, later Domain | Start faces, permanent and taster faces |

`DieThrower` remains as a thin coordinator, so the 40 or so scripts that use it do not all change at once.

The dependency goes one way: `ControllerThrowInput` sends a `ThrowRequest` to `DieThrower`. `DieReturnFlight` stays in `DiceSiege.Runtime` because `DieThrower` starts it directly; placing it in `Presentation` would create an assembly cycle.

## Order of the next splits

VR-related systems come first.

1. `DieThrower`: needed for controller throws
2. `EnemyManager`: damage rules (shield, armor arc, boss thresholds) into `Domain`
3. `DraftController` / `DraftScreen`: offer and placement rules apart from the screen
4. `RunController`: run flow, continue and saving into separate parts
5. `FtueSystem` / `TrainingSystem`: rewritten for controllers, since the lessons teach touch gestures

Every split keeps the behaviour unchanged and has its own `refactor/…` pull request.

## Testing

| Level | What | How |
|---|---|---|
| Unit | `Domain` rules | NUnit, EditMode, no scene |
| Play test | Boot → Main → level, console clean | After every pull request that changes code |
| Simulator | Camera, scale, controller input | Meta XR Simulator |
| Device | Throw feel, readability, 72 FPS | Meta Quest with the mentor |

## Open questions

- Final rig scale (D2), after the first VR scene
- World-space UI approach (D4), week 3
- New package name and product identity, before the first store build
- Meta App ID and entitlement check for the Alpha channel, before week 6
