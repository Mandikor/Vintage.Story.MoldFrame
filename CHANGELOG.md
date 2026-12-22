# Changelog

## Unreleased

- Added fired vanilla ingot molds in Vintage Story 1.22.8. Up to four share a layer, and each keeps its own cast when the frame is saved or moved.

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
