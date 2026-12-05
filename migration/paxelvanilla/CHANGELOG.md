# Changelog

All notable changes to this mod.

## Unreleased

- Packed mold frames now show their contained molds in GUI slots and when dropped in the world, preserving mold order, clay colors, and mixed stack heights. Reuse the placed-frame geometry without changing shape files; cache GUI meshes with bounded storage and release them on unload. Metal fill levels remain available in the tooltip.

- Added a configurable held-key override for temporary single-block mining (default V), with matching preview, per-player server synchronization, localized interaction hints, and guide instructions in all 34 languages. Releasing the key restores the selected pattern without changing saved item modes. Natural tree felling and existing xSkills integration are preserved.

- Reduced stone Paxel grid recipes from ten templates to seven by merging the separate peridotite recipes into the shared material variants. Stone Paxel assembly now requires two ropes instead of four. Updated material-disable patches while preserving handle ingredients, returned items, and crafting layouts.

- Reduced metal Paxel grid recipes from ten templates to seven by using the bronze assembly recipes for copper as well. Iron, meteoric iron, and steel recipes remain unchanged. Updated material-disable patch indices and coverage for the consolidated templates.

- Material switches now also exclude disabled metals from the Paxel head smithing recipe through `skipVariants`.
- Restricted mining modes by Paxel material: stone, including bone handles, has three modes; copper, bronze alloys, gold, and silver have five; iron, meteoric iron, and steel have six. Invalid or unavailable saved modes fall back to single-block mining. Restrictions are also enforced on the server.
- Neighbor updates are triggered for every block position actually changed by pattern mining, allowing unstable neighboring blocks to check their support again after the entire pattern has been mined.
- Shifted the checkerboard pattern by one cell: it targets twelve blocks and leaves the selected block intact. Natural trunks use normal tree felling regardless of the selected mode, and neighboring natural trunks are excluded from area patterns. Updated the preview and checkerboard icon.
- Added six Paxel mining modes accessible with F, each with its own SVG icon and localized name. Area patterns remain in the selected block-face plane; ore veins use a configurable spherical radius (default 20) and block limit (default 256). Added server-side mining, configuration synchronization, and an optional highlight preview. Increased the configuration schema to version 2 and suppressed duplicate native xSkills area modes.
- Added optional compatibility with xSkills Fork and xLib Fork. Tool queries for mining speed, momentum, and durability bonuses use the actual Paxel mining context without changing the shared `Tool` field. Tree felling invokes the original durability hook for each log block; XP remains handled by existing block events.
- Paxel mining animations are explicitly started through the first- and third-person animation managers during client-side mining. Running animations are not restarted every mining tick, and the previous animation stops when the material changes. Animation selection is independent of when the mouse button was pressed, and the tool-specific holding pose is limited to active use.
- Expanded language coverage from four to 34 files, using English as the reference. Corrected existing translations, added missing descriptions, and supplied display names for glue sticks and mold frames. At this stage, all languages contained the same 71 keys and covered all 405 item and block variants.
- Consolidated the 16 material-specific grid recipe files into `paxel-stone.json` and `paxel-metal.json`. Ten templates in each file use named material wildcards and `allowedVariants` to generate the same 85 crafting recipes. Replaced the 16 disabler files with `paxel-recipes.json`; configuration switches exclude materials through `skipVariants` without disabling the other variants of a template.
- Finished Paxels use four shared shapes instead of 23 material-specific files: stone and metal, each with a normal and a shiny version, based on the previous flint and copper shapes. Material, handle, and binding textures remain specific to each variant; obsidian, gold, and silver retain their reflection effects. Iron, meteoric iron, and steel now also use the shared metal geometry, while andesite uses the shared stone geometry.
- Added a configuration schema version. Loading preserves existing values and fills missing entries and empty sections with defaults; the saved, normalized instance is used immediately.

## 1.1.0 – 2026-11-15

### Changed

- **One Paxel instead of three:** Consolidated the previous `paxel-{material}-mp`, `paxel-{material}-ma`, and `paxel-{material}-ms` variants into a single `paxel-{material}` item.
- **Automatic tool behavior:** The tool type (pickaxe, axe, or shovel) now follows the material of the selected block. Manual tool-type switching with F has been removed.
- **Dynamic animation:** Attack and use animations automatically match the material of the block being mined. Simply targeting a block retains the neutral pickaxe animation.
- **Dynamic holding pose:** The Paxel is held like a pickaxe, axe, or shovel only while mining. Its pose no longer changes with every targeted block while walking around.
- **Tree felling:** Felling entire trees is now triggered by block material (`Wood`/`Leaves`) instead of the former axe mode.

### Removed

- Item variants with the `-mp`, `-ma`, and `-ms` suffixes, along with their tool-mode text and translations.
- Axe and shovel ready/idle animations (`axeready`, `shovelready`, `shovelidle`). They are no longer used because the holding pose changes only when mining.

### Fixed

- **Bone and meteoric iron variant properties:** The `*ByType` keys were ordered so that more general entries overwrote `bone-flint`, `bone-obsidian`, `bone-andesite`, and similar variants, as well as `meteoriciron`. More specific entries now come first.

## 1.0.1 – 2026-11-14

### Fixed

- **Third-person attack animation:** Axe mode used the nonexistent `axehit` animation. The mod now uses the animations defined in the item type (`pickaxe`, `axechop`, `shoveldig`).
- **Tree felling:** Custom duplicate definitions of `ICustomTreeFellingBehavior` and `EnumTreeFellingBehavior` hid the vanilla types, causing the behavior of vanilla blocks such as bamboo and fruit tree branches to be ignored. Removed the duplicates so the vanilla types are used.
- **Disabling stone Paxel recipes:** Disabling a stone Paxel left its corresponding `paxelhead` recipe active because the seventh patch was missing. The disabler patches for andesite, basalt, chert, flint, granite, obsidian, and peridotite now cover all seven recipes.
- **Configuration merging:** A missing entry in an existing configuration file could cause an exception that reset the entire configuration to defaults. Missing entries now retain their default values while existing values are preserved.
- **`gluedstick` cooking recipe:** Removed because it referenced the nonexistent `glued-stick-hot` item.
- **`paxelhead-old` smithing recipe:** Removed because it produced a nonexistent item (`paxelhead-old-{metal}`) and conflicted with the regular `paxelhead` recipe.

### Cleanup

- Removed decompiler artifacts from `SetToolMode`: replaced `DefaultInterpolatedStringHandler` with normal string interpolation, introduced descriptive variable names, and consolidated mode branches.
- Removed the unused, write-only `toolMode` item attribute.
- Renamed the `schematic-glider` texture key to `schematic-paxel` in the shape and item type.
- Moved unused source files (`ItemPaxel`, `ItemPaxelTier1`–`ItemPaxelTier4`, `ItemSchematicPaxel`, `BlockMoldFrame`) to the local, untracked `unused/` directory.
