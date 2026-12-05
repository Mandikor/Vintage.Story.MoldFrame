# Paxel Vanilla TODO

Work through the following items in order. Focus on completing and explaining existing features before adding new mechanics.

## 1. Add a survival crafting recipe for the mold frame

- [x] Define a 3 × 3 recipe: hammer/saw/chisel in the top row, plank/nails and strips/plank in the middle row, and two rods/plate/two rods in the bottom row. Use iron metal parts, any wood planks, and any tool material; each tool costs 20 durability.
- [x] Craft only an empty iron frame and retain the metal variant structure for future additions.
- [x] Check handbook discoverability and verify the recipe in survival mode. Both were confirmed in game.

## 2. Complete the in-game handbook documentation

Completed: the Paxel Guide, concise item descriptions, mold distinctions, readability, and bidirectional links have been confirmed in game. Next: improve status information and interaction feedback (section 3).

- [x] Explain automatic tool selection, mining patterns, and material restrictions in a standalone Paxel Guide.
- [x] Add concise descriptions for the Paxel, Paxel heads, raw molds, single-use molds, reusable molds, and mold frame, with links back to the guide.
- [x] Explain mold insertion, pouring, cast collection, Ctrl-removal, and automatic compaction.
- [x] Explain single-use versus reusable molds, heat damage, rain cooling, and thermal shock.
- [x] Add the approved mold-frame text to the English reference and all 34 language files, with native VTML input symbols.
- [x] Verify the mold-frame description and VTML input symbols in the in-game handbook.
- [x] Translate the guide and item descriptions into all 34 supported locales, using English as the reference and preserving localization keys and placeholders.
- [x] Check the instructions and links in the in-game handbook. All links, mold descriptions, and readability were confirmed in game.

## 3. Improve status information and interaction feedback

- [x] Show the selected mining mode in the Paxel item tooltip, including a correct fallback for unsupported saved modes and labels in all 34 locales.
- [x] Verify the mode tooltip in game. Each Paxel was confirmed to display its own selected mode independently.
- [x] Verify the single-block tooltip fallback in game with mining modes disabled in the configuration. Single-block mode was displayed correctly.
- [x] Verify that re-enabling mining modes restores each Paxel’s previously selected mode in its tooltip.
- [x] Disable the native F-key mode dialog and its interaction hint when mining modes are disabled, preserving other hints and the saved mode.
- [x] Verify in game that disabling mining modes prevents the F-key dialog. The single-block tooltip was also confirmed.
- [x] Verify F-key hint visibility and restoration of the dialog and hint after re-enabling mining modes in game. Confirmed in single-player testing.
- [x] Use the native partial-selection outline for the targeted mold and prioritize its localized slot, color, fill quantity, temperature, and casting state in the information display. Keep the full overview when targeting the frame base.
- [x] Give a short explanation in all 34 locales when removal is blocked by remaining metal, a cast has not hardened, a mold is incomplete, or the frame is full. Limit feedback to one message per frame every two seconds.
- [x] Verify blocked-action messages in game. All messages and the feedback limit while holding the right mouse button were confirmed.
- [x] Keep interaction hints consistent with the actual action requirements and limit repeated messages while a button is held. State-dependent hints and held-button feedback were confirmed in game.
- [x] Verify the targeted outline and information display in game, the frame-base overview with one through four molds, and updates after molds slide down.
- [x] Verify the focused information for empty, partially filled, hot, and hardened molds. Confirmed in single-player testing.

## 4. Complete multiplayer and xSkills validation

Complete these checks before implementing further gameplay features. Fix any failures as they are discovered.

- [ ] Test two players using Paxels of the same material with different mining modes and target materials.
- [ ] Verify server-controlled settings, previews, permissions, drops, XP, durability, and neighbor updates in multiplayer.
- [ ] Test simultaneous pouring, insertion, cast collection, and mold removal at the same frame; check for duplicated or lost items and metal.
- [x] Verify world save/load with partially filled molds. Contents were preserved and filling could continue with the same metal in single-player testing.
- [x] Verify interrupted and resumed pours, transitions between molds, and leaving/reloading the chunk with mixed-color molds and unfinished casts. No metal loss or duplication was observed in single-player gameplay.
- [ ] Verify multiplayer reconnects with mixed-color molds and unfinished casts.
- [x] Verify xSkills mining-speed and durability bonuses with the actual fork mods. Both were confirmed in single-player gameplay.
- [x] Verify xSkills momentum in gameplay. Confirmed in single-player testing.
- [x] Add xSkills casting compatibility for the mold frame by invoking the native casting hook for each mold's actual fill delta on the server. Preserve XP modifiers, Smelter rules, and last-pour overflow refunds without duplicating the standalone mold path.
- [x] Verify casting XP gains and the Smelter bonus for framed Paxel molds in single-player gameplay. Both were confirmed.
- [x] Verify xSkills casting XP and Smelter bonuses for partial pours, mixed stacks, and native mold slots five and six. Full or rejected pours grant no extra XP. Last-pour refunds preserve usable metal, exhausted crucibles become empty, and pouring animations stop correctly. Confirmed in single-player gameplay.
- [x] Verify native xSkills casting for standalone molds: casting grants XP and the Smelter bonus reduces the metal required to fill the mold. Confirmed in single-player gameplay.
- [ ] Verify xSkills casting behavior in multiplayer.
- [x] Verify that native xSkills Tunneler and Veinminer abilities do not activate for Paxels. Confirmed in single-player gameplay.
- [x] Verify that native xSkills Tunneler and Veinminer abilities remain available for vanilla pickaxes while staying suppressed for Paxels. Confirmed in single-player gameplay.
- [x] Update the README with all reported single-player results; keep untested multiplayer checks explicit.

## 5. Optional: temporary single-block override

Implemented after approval. Single-player testing confirmed held-key mining, rebinding, restoration of the previously selected mode on release, normal tree felling, and xSkills XP and bonuses. Remaining checks are listed below.

- [x] Approve a held-key single-block override while preserving the selected mining pattern.
- [x] Register a configurable native Controls binding, default V; exact modifier matching preserves native Ctrl+V.
- [x] While held, use single-block mining and a matching preview without changing the saved mode; releasing the key restores the selected pattern. Add localized hints and guide instructions in all 34 locales.
- [x] Pass 602 automated checks, including exact key modifiers, rebinding, release, unassignment, isolated player states, stale-state expiry, and localized handbook hotkeys.
- [x] Verify single-block mining while holding V and changing the binding in Controls. Both were confirmed in single-player gameplay.
- [x] Integrate the temporary single-block instructions into the mining modes and preview section in all 34 guide translations. Guide placement and the prefixed Controls label were confirmed in game.
- [x] Verify that releasing the override restores the previously selected mining mode and that normal tree felling and xSkills XP and bonuses work correctly. Confirmed in single-player gameplay.
- [x] Verify temporary single-block mining with the checkerboard pattern and restoration of the checkerboard on release. Confirmed in single-player gameplay.
- [ ] Verify client/server agreement for the temporary single-block override in multiplayer.

## Mold reuse configuration

- [x] Add `MoldSingleUse` (default `true`) with migration to configuration schema 3.
- [x] Apply the setting to standalone Paxel molds and framed molds; fire clay molds always remain reusable when collecting heads.
- [x] Preserve existing rain cooling and thermal-shock rules, including for fire clay.
- [x] Update configuration-sensitive tooltips, handbook entries, and guide notes in all 34 locales.
- [x] Verify both settings in game. Correct switching and display were confirmed for `true` and `false`.
- [x] Verify head collection and mold retention inside and outside the frame, including existing saved molds. Confirmed in single-player testing.
- [ ] Verify mold reuse settings and retention agree between the multiplayer server and clients.

## Mixed vanilla and Paxel mold stacks

- [x] Use twelve voxels of stack height: four Paxel molds, six flat vanilla molds, or mixed stacks.
- [x] Support fired vanilla axe, pickaxe, shovel, falx blade, ordinary hammer, hoe, prospecting pick, and lamellae molds.
- [x] Reject anvil, helve-hammer-head, and ingot molds with localized feedback; report insufficient remaining height separately.
- [x] Compose original mold models with the empty frame; calculate selection boxes and fill heights from the mixed stack.
- [x] Remove the four prefilled frame shapes and rename the unchanged empty frame model to `moldframe.json`. Update all model references.
- [x] Preserve individual casting rules, temperatures, colors, compaction, save/load, and xSkills fill accounting in all six slots.
- [x] Update mold-frame handbook text, filling instructions, and feedback in all 34 locales.
- [x] Color the native selection outline orange only when targeting an inserted mold; retain the normal color on the frame base.
- [x] Verify insertion, removal, and compaction for Paxel-only, vanilla-only, and mixed stacks. Confirmed in single-player gameplay.
- [x] Verify the orange outline on the targeted mold, default outlines elsewhere, and correct warning messages. Confirmed in single-player gameplay.
- [x] Verify pouring molten metal into Paxel-only, vanilla-only, and mixed stacks. Confirmed in single-player gameplay.
- [x] Verify six native molds, four Paxel molds, full and partially occupied mixed stacks, insufficient-height rejection without item consumption, and insertion-hint filtering. All capacity combinations were confirmed in single-player gameplay.
- [x] Verify original mold shapes and colors, mixed-stack alignment without gaps or clipping, partial/full metal surfaces below the rim without flickering, and correctly fitting orange outlines including slots five and six. Confirmed in single-player gameplay.
- [x] Verify correct native and Paxel casting outputs and metal quantities in a mixed stack without Smelter: 300 units per Paxel mold and 100 per flat vanilla mold. Confirmed in single-player gameplay.
- [x] Verify collection and refilling with both MoldSingleUse settings: ordinary Paxel molds are consumed only when enabled; fire clay Paxel molds and supported vanilla molds remain reusable. Confirmed in single-player gameplay.
- [x] Verify mixed-stack persistence after world save/load and after breaking, storing, and replacing the packed frame. Mold types, order, colors, fill quantities, and temperatures were retained correctly, with normal cooling; partial molds could be filled further with the same metal. Confirmed in single-player gameplay.
- [x] Verify mixed-stack rain cooling, topmost-only thermal shock and compaction, and heat damage with either a native or Paxel mold on top. Confirmed in single-player gameplay.
- [x] Verify mixed-stack xSkills XP and Smelter bonuses, including slots five and six and last-pour handling. Confirmed in single-player gameplay.
- [ ] Verify mixed-stack behavior in multiplayer.

## Frame definition and handbook container discovery

- [x] Remove frame color/count variants and unused clay textures, retain the metal variant, and update recipe output, names, guide links, and packed-frame drops.
- [x] Include the frame exactly once in the native display-container row for supported fired molds, preserving existing containers and excluding unsupported/raw molds.
- [x] Verify that the frame appears as a handbook container for every supported mold. Confirmed in single-player gameplay.
- [x] Verify the simplified frame recipe, correct English/German name, single creative entry, handbook icon link, and exclusion of unsupported molds. All were confirmed in single-player gameplay.

## Packed frame item tooltip

- [x] Show the contained mold count and ordered mold names/colors, fill quantities/capacities, metals, casting states, and temperatures in the frame item tooltip, including an empty-frame count.
- [x] Localize the contents heading in all 34 languages and reuse native translations for casting details. Read a copy of saved contents without modifying stored mold or temperature data.
- [x] Verify correct item-tooltip contents for empty and filled frames and updated contents after removal. Confirmed in single-player gameplay.
- [x] Verify the frame item tooltip with six native molds and after saving and reloading the world. Contents remained correctly displayed. Confirmed in single-player gameplay.

## Packed frame item appearance

- [x] Render contained Paxel/native molds in GUI slots and dropped items using the existing shapes, preserving order, colors, and stack heights. Keep metal fill levels in the tooltip.
- [x] Share geometry generation with placed frames, bound the GUI mesh cache, and release uploaded meshes when unloaded.
- [x] Pass 612 automated checks, including mixed geometry heights, unchanged saved contents, shared GUI/dropped-item meshes, replacement after removal, empty-frame fallback, bounded cache eviction, and unload disposal.
- [x] Verify empty, four-Paxel, six-native, and mixed frame icons in game. All frame variants were displayed correctly, including after saving and reloading the world. Confirmed in single-player gameplay.
- [x] Verify the contents display of dropped frames in single-player gameplay. The dropped-frame rendering test was confirmed successful.

## Consolidated metal Paxel recipes

- [x] Merge copper into the three existing bronze/gold/silver assembly templates, reducing metal recipes from ten templates to seven while preserving iron-family recipes and the shared head recipe.
- [x] Update material-disable patches and verify native recipe generation and JSON patch application for all 512 combinations of the nine metal switches.
- [x] Verify the changed metal recipes in game, including the consolidated copper recipes. All changed and adjusted recipes were confirmed working in single-player gameplay; material-disable coverage is verified by the automated checks above.

## Consolidated stone Paxel recipes

- [x] Merge separate peridotite recipes into the shared stone templates, reducing ten templates to seven and preserving the two-rope assembly cost.
- [x] Update material-disable patches and verify native recipe generation for all 128 combinations of the seven stone switches.
- [x] Verify the changed stone recipes in game, including shared peridotite recipes and the two-rope cost. All changed and adjusted recipes were confirmed working in single-player gameplay; material-disable coverage is verified by the automated checks above.

## Working constraints

- Preserve existing gameplay and item codes unless a change is explicitly agreed.
- Do not edit the user-maintained shape files without explicit authorization.
- Keep documentation and commit messages in English.
- Run checks relevant to each change and record gameplay validation separately from automated checks.
