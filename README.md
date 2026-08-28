# Grind & Stir On Demand

A [Potion Craft](https://store.steampowered.com/app/1210320/) mod that grinds and
stirs for you — but only when you press the key.

Deliberately **not** automatic. Most automation mods take the decision away from
you; partial grinds and partial stirs are real tools in this game, and an
always-on mod removes them. Here nothing happens until you ask.

| Key | Action |
|---|---|
| **V** | Grind the ingredient in the mortar to maximum |
| **X** | Stir the potion to the end of the current ingredient path |

Both keys are remappable. Tested against **Potion Craft 2.0.2**.

## Installation

1. Install [BepInEx 5.x, 64-bit](https://github.com/BepInEx/BepInEx/releases/latest).
   Extract it into your Potion Craft folder — you should end up with `winhttp.dll`
   and a `BepInEx` folder next to `Potion Craft.exe`.
2. Download `PotionCraftGrindOnDemand.dll` from
   [Releases](../../releases) and drop it in `Potion Craft/BepInEx/plugins/`.
3. Launch the game once to generate the config file.

**On Linux / Steam Deck (Proton)**, also set this in the game's Steam launch options,
or BepInEx will never load:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

## Configuration

`BepInEx/config/com.msy.potioncraft.grindondemand.cfg`, created on first run.

| Setting | Default | Meaning |
|---|---|---|
| `GrindToMaxKey` | `V` | Grind hotkey. Any Unity InputSystem key name. |
| `StirToEndKey` | `X` | Stir hotkey. |
| `GrindLeaves` | `true` | Also break down whole leaves, not just the powder pile. |
| `ShowLogMessages` | `false` | Log each keypress to the BepInEx console. |

`V` and `X` were chosen by reading the game's own `PotionCraft.InputSystem.Commands`
table — neither is bound by the game. (`G`, the obvious choice for "grind", opens
the goals journal.)

## How it works

**No Harmony patches.** The mod only calls public game methods on a keypress, so
there is no hook to go stale when the game updates. Reflection is used for exactly
two private members on `SubstanceGrinding`.

### Grinding
Reads `Managers.Ingredient.mortar.ContainedStack`, then:

1. Repeatedly calls the game's own `IngredientFromStack.TryToGrind()` on every live
   leaf until none remain. Using the game's method — rather than writing
   `leavesGrindStatus` directly — keeps visuals and state in sync, because each call
   reports its change back through `IncreaseLeavesGrindStatus`. Writing the field
   directly leaves whole leaves visible in a mortar the game thinks is fully ground.
2. Sets `grindTicksPerformed` to `GrindTicksToFullGrind` and `CurrentGrindStatus` to
   `1f`. Assigning `CurrentGrindStatus` triggers the game's own
   `UpdateOverallGrindStatus`, which is what actually moves the potion on the map.

### Stirring
Sets `Managers.RecipeMap.indicator.lengthToDeleteFromPath` to the remaining path
length from `PathMapItem.GetFixedPathLength()`. The game's own
`DeleteSegmentsFromPath_FixedUpdate` then drains that a slice per physics tick — the
same code path a manual stir uses — so the movement stays animated and the recipe's
spoon marks are recorded at normal per-tick magnitudes.

Passing an arbitrarily large value instead would also "work", since the routine
self-terminates at the path end, but it writes that magnitude into the recipe's
spoon marks and corrupts them. Hence the exact length.

Stirring is skipped while philosopher's salt is in the cauldron, matching the
game's own rule.

## Building

Game assemblies are not distributed with this repo. Copy them from your own install:

```bash
mkdir -p lib
cp "<Potion Craft>/Potion Craft_Data/Managed/"{PotionCraft.Scripts,PotionCraft.Core,Unity.InputSystem}.dll lib/
dotnet build -c Release
```

Output lands in `bin/Release/netstandard2.1/PotionCraftGrindOnDemand.dll`.

Building against the DLLs from the version you actually play is the point — if the
game's API moves, you get a compile error naming the exact spot instead of a
runtime crash.

## License

MIT — see [LICENSE](LICENSE).

Not affiliated with Niceplay Games or tinyBuild.
