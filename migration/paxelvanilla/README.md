# Paxel Vanilla

A Vintage Story multitool combining a pickaxe, axe, and shovel. The tool type and mining animation change automatically to match the targeted block material.

## Paxel mold frame

The iron mold frame has twelve voxels of usable stack height. It holds four fired Paxel molds (three voxels each), six flat vanilla molds (two voxels each), or mixed stacks that fit this height. Right-click with a mold to add it. Each mold keeps its own clay color, metal content, temperature, and normal casting rules. Pouring fills compatible molds from bottom to top, using 300 units per Paxel head or 100 units per flat vanilla mold.

Supported vanilla molds are axe, pickaxe, shovel, falx blade, ordinary hammer, hoe, prospecting pick, and lamellae. Anvil, helve-hammer-head, and ingot molds are rejected with localized feedback. A separate message explains insufficient remaining height. Vanilla molds keep their normal reuse behavior; `MoldSingleUse` affects only Paxel molds.

Placement follows the player’s viewing direction, with the upper handles on the left and right. The add-mold interaction hint lists only supported molds that fit the remaining height and disappears when no mold fits.

The native selection outline marks only the targeted mold in orange. The frame base retains the normal selection color. Its information display highlights that mold’s slot and clay-colored name and shows the normal fill, temperature, and casting-state information. Targeting the frame base shows the overview of all inserted molds. Selection is evaluated per player and follows the current slot positions after molds slide down. In-game testing has confirmed the individual outline and information display, the base overview with one through four molds, and correct information updates after compaction. Single-player testing has also confirmed the focused information for empty, partially filled, hot, and hardened molds.

Right-click a filled, hardened mold with an empty active hand to collect its head. Single-use molds are consumed; reusable molds remain. **Ctrl + right-click** an empty mold with an empty active hand to remove that specific mold. Molds above an emptied position slide down automatically. Filled molds cannot be removed.

The frame item tooltip lists the contained molds in stack order, including each mold name/color, fill quantity and capacity, metal, casting state, and temperature. Empty frames show a count of zero. These details are read from a copy of the saved contents; displaying the tooltip does not modify them. Single-player testing has confirmed correct contents for empty and filled frames and updated item-tooltip contents after removal. Single-player testing also confirmed that the item tooltip retains the contents of all six native molds after saving and reloading the world.

Packed frames also display their contained molds in inventory and other GUI slots and when dropped in the world, preserving mold order, clay colors, and the different heights of Paxel and native molds. Metal fill levels remain in the tooltip. Item meshes reuse the same geometry assembly as placed frames, are cached by mold sequence, and are released when unloaded. Single-player testing confirmed correct GUI appearance for all frame variants, including after saving and reloading the world. Single-player testing also confirmed correct contents rendering for dropped frames.

Breaking the frame preserves its contents inside the dropped frame item, including unfinished casts. Place it again to restore them. Its metal variant remains `iron` so more metals can be added later.

Craft an empty frame in a 3 × 3 grid:

| | | |
| --- | --- | --- |
| Hammer | Saw | Chisel |
| Plank | Iron nails and strips | Plank |
| 2 iron rods | Iron plate | 2 iron rods |

Each plank can be any wood type. Tools can be made from any material and each loses 20 durability per frame. The recipe consumes two planks, one unit of iron nails and strips, four iron rods, and one iron plate. It produces one empty iron frame without molds. Survival crafting and recipe visibility in the handbook have been confirmed in game.

Rain and watering cool only the topmost mold, using the normal thermal-shock rules. A shattered mold is removed and its recoverable metal bits drop beside the frame. Contact with an exposed mold hotter than 300 °C causes the same intermittent fire damage as a normal tool mold.

Single-player testing has confirmed placement orientation, state-dependent interaction hints, the metal surface height, contact damage, and hot molds shattering in rain. Automated checks cover casting, individual colors and temperatures, removal and compaction, save/load, cooling, and thermal shock. Single-player save/load testing has confirmed that partially filled molds retain their contents and can subsequently be filled with the same metal. Interrupted/resumed pours, transitions between molds, and leaving/reloading the chunk have also been confirmed to preserve partial fills without metal loss or duplication. Multiplayer reconnects and multiplayer interaction still require targeted in-game testing.

The mixed-stack extension composes the empty frame from `shapes/block/metal/moldframe/moldframe.json` with the original mold models at runtime. The four prefilled frame shapes have been removed. The frame has only a metal variant and uses block code `paxelvanilla:moldframe-iron`; clay color and mold count are stored only in the inserted molds. Automated checks cover six native molds, mixed capacity, native casting outputs, dynamic selection and metal heights, individual colors, save/load, exclusion rules, and xSkills accounting in slots five and six. Single-player gameplay has confirmed insertion, removal, compaction, and molten-metal filling for Paxel-only, vanilla-only, and mixed stacks. The targeted mold outline is orange, other outlines keep the default color, and warning messages display correctly. Single-player testing has also confirmed all tested capacity combinations, insufficient-height rejection without item consumption, and insertion hints restricted to molds that fit. Original mold shapes and colors, mixed-stack alignment, partial/full metal surfaces below the rim without clipping or flickering, and correctly fitting orange outlines including slots five and six were confirmed. Mixed-stack testing without Smelter has confirmed the correct native/Paxel outputs and metal requirements (100/300 units), collection and refilling under both MoldSingleUse settings, and retention of fire clay Paxel molds and supported vanilla molds. World save/load and breaking, storing, and replacing a packed mixed frame have also been confirmed to preserve mold types, order, colors, fill quantities, and temperatures with normal cooling; partial molds can be filled further with the same metal. Mixed-stack rain cooling, topmost-only thermal shock and compaction, and heat damage have been confirmed with either a native or Paxel mold on top. xSkills casting XP and Smelter bonuses have also been confirmed for mixed stacks and native slots five and six, including correct handling of the last pour. Multiplayer verification remains pending.

Supported fired molds also list the frame in the native display-container row in the handbook, alongside existing storage options. Raw molds, anvil molds, helve-hammer-head molds, and ingot molds do not list it. Automated checks exercise the actual native row and its exclusion rules. Single-player testing has confirmed that the frame appears as a container only for supported molds and that its icon opens the frame handbook entry. The simplified frame recipe, correct English/German display name, and single creative-inventory entry have also been confirmed.

## Mining modes and preview

Hold **V** to temporarily mine a single block and hide extra pattern highlights; release it to resume the selected pattern. Change **paxelvanilla: Temporary single-block mining (hold)** in the game Controls settings to rebind or unassign the key. The saved mode, F-menu selection, and inventory tooltip remain unchanged. Natural trunks retain normal tree felling. The server tracks the override per player, and normal XP, durability, tool selection, and xSkills rules still apply. Ctrl+V retains the native coordinates action with the default binding. Single-player testing confirmed single-block mining while holding V, rebinding in Controls, the prefixed Controls label, and the guide instructions within the mining modes and preview section. Single-player testing also confirmed restoration of the previously selected mining mode on release, normal tree felling, and correct xSkills XP and bonuses. Single-player testing also confirmed switching from checkerboard to single-block mining while held and restoring checkerboard on release. Multiplayer validation remains pending.

Press **F** to select a mining pattern for each Paxel. Available modes depend on its material:

| Material | Available modes |
| --- | --- |
| Stone, including bone-handle variants | Single block, 1 × 2, 1 × 3 |
| Copper, tin bronze, bismuth bronze, black bronze, gold, silver | Single block, 1 × 2, 1 × 3, 3 × 3, checkerboard |
| Iron, meteoric iron, steel | All six modes, including ore veins |

These restrictions apply both to the selection menu and to server-side mining. Unsupported saved mode values fall back to single-block mode.

The Paxel item tooltip displays the effective mining mode using the same material restrictions and configuration as mining itself. Invalid saved modes or globally disabled mining modes display single-block mode without changing the saved choice. The tooltip label and mode names are localized in all supported languages. In-game testing has confirmed that each Paxel displays its own mode independently, disabling mining modes displays single-block mode, and re-enabling them restores each Paxel’s previously selected mode in its tooltip.

With mining modes disabled, the Paxel exposes no tool-mode selection to the native F-key dialog and hides its F-key interaction hint. Other interaction hints remain available. In-game testing has confirmed that pressing F does not open the dialog and the tooltip displays single-block mode. Single-player testing has also confirmed F-key hint visibility and restoration of the dialog and hint after re-enabling mining modes.

On walls, the two-block mode extends upwards; the three-block mode extends above and below the target. On floors and ceilings, the rows follow the player's viewing direction. Patterns stay in the plane of the selected block face. The 5 × 5 checkerboard removes 12 blocks and leaves the targeted block intact.

Targeting a naturally grown tree trunk uses the normal tree-felling behavior in every mode. Area patterns skip adjacent naturally grown trunks. Placed logs can still be mined using patterns.

Configuration schema version 2 adds the following section:

```json
"MiningModes": {
  "Enabled": true,
  "HighlightEnabled": true,
  "VeinRadius": 20,
  "VeinMaxBlocks": 256
}
```

The server controls mode availability, vein radius, and block limits. Clients receive these settings when joining the world. Players can also disable the preview locally. Radius values are restricted to 1–64 and block limits to 1–4096; invalid values are corrected when loading the configuration.

The vein limit includes the starting block. Vein mining follows connected blocks of the same ore type, including diagonal connections and different ore grades or host rocks, within a sphere centered on the starting block. Non-ore targets are mined individually in vein mode.

Additional targets are only searched in loaded chunks. Protected, reinforced, and insufficiently tiered blocks are skipped. Area patterns also skip block entities and blocks requiring a different tool type. Remaining durability conservatively limits the target count. Breaking or replacing the tool ends the operation. Actual mining and repeated access checks run on the server.

Each block uses the normal item mining hook for drops, XP, and durability. Neighbor updates run after the complete pattern so unstable blocks can recheck their support. Paxel modes suppress the native xSkills area/vein selector to prevent duplicate mining.

The preview uses the same target calculation and disappears when looking away, changing tools, or leaving the world. Vein previews are recalculated at most twice per second while targeting the same block. Changes to the world, durability, or unsynchronized claims can temporarily cause differences between the preview and actual mining.

## xSkills Fork / xLib Fork

Compatibility activates automatically when `xskillsfork` or `xlibfork` is loaded. Without these mods, no compatibility patches are installed. There is no additional hard mod dependency or compatibility configuration switch.

The inspected integration points come from [`DeadSigma/xskills-fork_xlib-fork`](https://github.com/DeadSigma/xskills-fork_xlib-fork/tree/a9a7fa31351c751b955d413e27eb091696f09633/mods/xskills).

Direct `Tool` reads for mining speed, momentum, and durability bonuses use the currently processed block material for Paxels. The shared `Tool` field remains unchanged. Context is thread-local, restored after nested actions, and cleaned up even after exceptions.

Tree felling invokes the original xSkills durability hook after damaging the tool for each log, provided xSkills has activated that hook. XP and drops still come exclusively from existing block events; compatibility does not award additional XP. Automatically refilled replacement tools do not receive durability refunds for the broken tool.

At startup, the log reports `Paxel xSkills compatibility enabled` and the number of patched methods. Unsupported integration methods produce warnings. The tree durability hook may initially be pending because xSkills installs some patches later; it is bound when processing a log after the native hook becomes active.

### Validation status

Single-player testing has confirmed the mining patterns, preview, icons, material restrictions, tree-felling fallback, neighbor updates and falling unstable blocks, material-specific XP assignment, and durability consumption.

Single-player gameplay testing has confirmed xSkills mining-speed and durability bonuses, momentum, and suppression of the native Tunneler and Veinminer abilities for Paxels. The corresponding abilities were also confirmed to remain available for vanilla pickaxes while staying suppressed for Paxels. Multiplayer testing remains outstanding.

Casting integration also covers framed Paxel molds. On the server, the bridge records each mold's fill before a crucible pour and invokes xSkills' own casting hook for each mold that received metal. This preserves its Metalworking XP calculation, player modifiers, Smelter bonus, and restrictions on remeltable products. Bonus metal does not earn additional XP. Any overflow refund on the last pour returns to the original filled crucible instead of being attached to an empty crucible item. Standalone molds retain the native xSkills path, and client prediction does not award additional XP. The bridge only runs while xSkills' native crucible hook is active. Single-player gameplay testing has confirmed casting XP gains and the Smelter bonus for the mold frame.

Automated checks cover the casting adapter's fill accounting, refund handling, native standalone path, and cleanup. The scoped lookup patch was also verified against the installed xSkills Fork 1.1.16 binary; single-player testing has also confirmed partial/multi-mold pours, no extra XP on full or rejected pours, last-pour metal refunds into usable crucibles, correct empty-crucible replacement, and stopping the pouring animation. Standalone molds have also been confirmed to grant casting XP and require less metal with the Smelter bonus. Multiplayer verification remains pending.

Automated checks are maintained in the local development workspace and are not included in this repository. They use minimal compiled stand-ins for the optional mods and do not replace testing with the actual fork DLLs. For further testing, compare stone/ore, soil, and whole-tree mining with vanilla tools, and test two players using the same Paxel material.

## Translations

`paxelvanilla/assets/paxelvanilla/lang/en.json` is the English reference. All 34 language files contain the same 91 keys, covering the 33 languages listed in the inspected game version's language menu plus the bundled Romanian locale.

Blocked mold-frame actions display localized feedback: molds containing metal cannot be removed, unfinished casts must be filled completely, finished casts must harden before collection, and a full frame cannot accept another mold. Feedback is limited to one message per frame every two seconds on the client. In-game testing has confirmed all blocked-action messages and the feedback limit while holding the right mouse button.

The Paxel Guide is a standalone page in the handbook guide category. It explains tool selection, material restrictions, mining patterns, preview and durability limits, tree felling, ore veins, crafting, casting, and mold-frame operation. It links to concrete Paxel, head, raw mold, single-use mold, reusable mold, and frame entries. Those entries provide short descriptions and a link back to the guide.

The detailed mold-frame text now appears in the guide. VTML tags render tool-mode selection, Ctrl, and the right mouse button as native input symbols. In-game testing has confirmed all bidirectional links, the correct descriptions for different mold types, and text readability. Automated checks validate all localized markup, link page codes, and material-dependent handbook sections using the native game resolver.

Material names follow the game's translations where appropriate; missing or technically incorrect terms have been supplied or corrected. Tool, mold, schematic, glue-stick, mold-frame, and mining-mode names are localized, along with description text.

New or modified English entries must be reflected in every locale. Preserve keys, wildcards, placeholders, and formatting tags. The original Japanese item translations were contributed by Macoto Hino and have been standardized and completed here. New translations are AI-assisted and have not all been reviewed by native speakers or tested in-game.

## Recipe files

Paxel and Paxel-head grid recipes are grouped in `recipes/grid/paxel-stone.json` and `recipes/grid/paxel-metal.json`. Each file contains seven templates, using named material wildcards and `allowedVariants`.

Stone recipes share their material variants, including peridotite, across three wooden-handle and three bone-handle assembly templates plus one head template. All stone Paxel assembly recipes require two ropes. Wooden and bone handles retain their different ingredients and returned items.

Related tool ingredients share the name `material`, allowing the game to generate matching ingredients and outputs for each variant. Copper uses the same three assembly templates as the bronze alloys, gold, and silver. Iron, meteoric iron, and steel retain their separate recipes unchanged. The shared Paxel-head recipe covers all nine metals. Different quantities, returned items, and crafting layouts remain separate templates.

`patches/disabler/paxel-recipes.json` adds disabled materials to the `skipVariants` lists of all named material ingredients. When changing templates, update the patches' recipe indices, ingredient keys, and variant lists accordingly.

`patches/disabler/paxel-smithing.json` applies the same metal switches to the Paxel-head smithing recipe by adding disabled metals to its ingredient's `skipVariants` list.

## Configuration

`Paxel_Vanilla_Config.json` has its own `ConfigVersion`, independent of the mod version. Files without a version number are treated as version 0.

Schema version 3 adds the top-level option `"MoldSingleUse": true`. With the default `true`, ordinary Paxel molds are consumed when releasing a completed cast. Set it to `false` to make all Paxel molds reusable, both individually placed and inside the mold frame. Fire clay molds are always retained when collecting a head, regardless of this setting. Rain cooling and possible thermal-shock breakage remain unchanged for every mold type.

The setting is applied when the world starts; restart the world or server after changing it. The server patches the mold block attributes, which the game synchronizes to clients. Tooltips and handbook entries use these effective attributes. Existing configuration files gain the new default while keeping their previous settings. Single-player testing has confirmed correct switching and display for both values, head collection and mold retention inside and outside the frame, and behavior with existing saved molds. Dedicated multiplayer synchronization checks remain pending.

Loading preserves existing settings, fills missing entries and null sections with defaults, and saves the normalized configuration under the same filename. The normalized instance is used immediately. Files already carrying the current version are normalized as well.

When changing the configuration schema, increment `ConfigClient.CurrentConfigVersion` and add defaults in `Config.cs` or the relevant settings class. Files carrying a newer schema version than the mod supports are not overwritten; loading reports an error.

## Repository contents

This repository contains the mod assets and source code under `paxelvanilla/`, its icon and metadata, and `LICENSE.txt`, `README.md`, `TODO.md`, and `CHANGELOG.md`.

Build projects, scripts, editor settings, automated tests, and development tooling are maintained locally and are intentionally excluded from this repository.
