# Mold Frame

A standalone Vintage Story mod by Mandikor for stacking and filling multiple fired tool molds in one iron frame. Development version: **0.1.0**, targeting Vintage Story **1.22.x** and .NET 10.

## Features

- Six supported flat Vanilla molds or four optional Paxel molds, with mixed stacks up to twelve voxels of mold height.
- Vanilla axe, pickaxe, shovel, falx blade, ordinary hammer, hoe, prospecting pick, and lamellae molds. Anvil, helve-hammer-head, and ingot molds are excluded.
- Original mold shapes and clay colors, bottom-to-top filling, individual casting rules, automatic downward compaction, and Ctrl-right-click removal of empty, cool molds.
- Focused orange selection outlines, localized status and warning text, heat damage, and topmost-only rain cooling and thermal shock.
- Packed-frame contents retained on breaking and placement, shown in tooltips, inventory models, and dropped-item models. Metal fill details remain in tooltips.
- Iron-frame survival recipe using iron parts, any planks, and a hammer, saw, and chisel at twenty durability each.
- Handbook entries and native supported-container discovery. Frame translation keys are included for 34 locales; English and German guides have been adapted for the standalone mod. The remaining inherited guides require editorial review for Vanilla-first wording.
- Optional xSkills Fork casting XP and Smelter integration. No required Paxel, xSkills, or xLib dependency.
- Optional Ardyn Leveling casting integration uses Ardyn's own XP and talent rules for framed tool molds.
- Optional Wear and Tear integration applies its tool mold wear on successful cast collection and preserves individual mold durability during storage and transport.

## Optional Paxel support

When Paxel Vanilla is installed, its fired Paxel molds are recognized as three-voxel molds and retain their original capacities and single-use/reuse rules. Paxel configuration remains owned by Paxel Vanilla. This mod does not register Paxel items or change mining behavior.

The original Paxel frame remains available during the transition; `moldframe:moldframe-iron` is a separate block with distinct class and Harmony identifiers. There is no automatic conversion of old Paxel frame items or placed blocks. Both frame implementations can coexist for testing. Do not remove the original implementation until the standalone mod is validated.

## Development

Set `VINTAGE_STORY` to the installed game directory, then run:

```powershell
dotnet build moldframe/moldframe.csproj
dotnet run --project tests/FrameChecks/FrameChecks.csproj
dotnet publish moldframe/moldframe.csproj -c Release
```

The Visual Studio launch profiles use the dedicated `net10moldframe` test world. Assets are copied into the build output; the project also supports the template's existing asset origin and Cake build tooling. Game-provided DLLs remain external references. The migration snapshot is outside the active project and is not compiled or packaged.

## Validation

The standalone project builds without warnings or errors and passes **198 automated checks**. Checks cover native and optional Paxel molds, mixed stacks, casting accounting, GUI/drop meshes, tooltips, selection, localization, and a simulated legacy Paxel casting adapter. Tests do not require the Paxel DLL.

All gameplay results recorded in the migration snapshot belong to the original Paxel implementation. The standalone mod still needs in-game testing alone, with Paxel Vanilla, with the actual xSkills Fork, and in multiplayer. A dedicated icon and broader third-party mold support are future work.

See [TODO.md](TODO.md) and [MIGRATION.md](MIGRATION.md). License: MIT.
