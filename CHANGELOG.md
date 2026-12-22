# Changelog

## Unreleased

- Added bulk pouring for mixed frames. Hold right-click with a crucible of liquid metal while targeting the frame overview to fill compatible cavities from bottom to top. Playtesting confirmed the pouring animation, bottom-to-top order and existing single-cavity controls.
- Added ingot casting XP for both single-cavity and bulk pours. Playtesting confirmed XP while pouring with xSkills Fork and Null Skills, on hardening with Prosequor, and on ingot collection with Ardyn Leveling.
- Extended Wear and Tear support to framed ingot molds. Playtesting with 1.6.1 confirmed wear on ingot collection, percentage durability in the cavity tooltip and breakage of the affected mold at zero durability.
- Restored Carry On's pickup hint on frames. Playtesting confirmed that it shows the empty-hands icon and the Shift key.
- Added bulk-pour instructions and a frame-base interaction hint in all 34 supported languages. Playtesting confirmed that the handbook section renders and the hint appears when targeting the frame base.

## 0.2.2

- Added fired vanilla ingot molds in Vintage Story 1.22.8. Up to four share one layer, and ingot and tool mold layers can share a frame.
- Each ingot cavity can be targeted, filled and emptied independently. Partial fills retain their metal, fill level, temperature and casting state when saved or moved.
- New ingot molds fill vacant slots on existing layers, including below tool molds.
- Frame overviews group ingot molds with the same displayed casting state. Targeting a mold still shows its individual fill and temperature.
- In-game checks confirmed mixed pouring, saving and reloading a partial ingot fill, topping it up and collecting the ingot. They also confirmed rendering, individual targeting of four cavities, empty-mold removal and compaction, refilling a vacant slot and the compact tooltip.

## 0.2.1

- **Null Skills:** Added support for Metalworking XP and the Smelter bonus when pouring into tool molds in a frame.
- **Prosequor:** Added support for Metalworking XP. The player who poured the metal earns XP when a full tool mold hardens in the frame.
- **Ardyn Leveling:** Fixed missing Foundry XP when collecting a tool head from a framed mold. Verified in Survival with Ardyn Leveling 1.0.87.
- **Level UP:** Removed Mold Frame’s custom Smithing XP awards for collecting casts from framed and standalone molds. Level UP 3.1.1 has no native XP rule for pouring metal or collecting casts.

## 0.2.0 - 2026-12-05

Packaged the standalone mod as `moldframe_v0.2.0.zip`. Gameplay testing used Vintage Story 1.22.7.

### Frames and casting

- Added standalone iron mold frames in sizes S, M, L and XL with 6, 12, 24 and 36 voxels of mold capacity.
- Added Survival recipes for crafting, combining and splitting frames, plus a dedicated Creative tab and a stack limit of four for empty frames.
- Generalized mold admission to compatible fired tool molds with a centered 14 × 14 voxel footprint. Recognized both modern and legacy fired-state variants and allowed different mold heights in the same frame.
- Added targeted Shift-right-click pouring, cast collection and Ctrl-right-click removal of empty, cool molds. Molds above a removed or consumed mold slide down.
- Added per-mold selection across tall frames, size-specific collision and heat damage from hot molds. Limited rain cooling and thermal shock to the exposed mold.
- Preserved mold contents when moving a frame. Displayed stored molds in inventory, held and dropped models, with casting state in tooltips.
- Added a standalone handbook guide, localized frame labels and a dedicated mod icon.

### Compatibility

- Added Carry On support with size-dependent movement penalties, back carrying for S through L, hot-frame pickup restrictions and facing-based placement.
- Integrated xSkills Fork casting XP and Smelter savings, including refunds when a pour would empty the crucible.
- Integrated Level UP smithing XP for collecting casts from framed and standalone tool molds.
- Integrated Ardyn Leveling casting rules for framed molds and verified Foundry XP, metal savings, faster pouring and cooling protection in Survival.
- Integrated Wear and Tear durability per mold, preserved wear during storage and transport, and added audible breakage at zero durability.
