# Mold frame extraction

The unmodified reference snapshot is in `migration/paxelvanilla/`. It was copied from Paxel Vanilla commit `3e34a8a` on 2026-11-26. `migration/manifest.json` records every copied file and its SHA-256 checksum.

The snapshot remains unchanged outside the active project. The generated template has now been replaced by the standalone Mold Frame foundation in `moldframe/`, with independent identifiers, frame assets, optional Paxel recognition, a casting-only xSkills bridge, and 198 passing checks. The snapshot is a reference, not a complete copy of Paxel Vanilla.

## Included files

- Frame block, block entity, shared mesh generation, GUI and dropped-item rendering.
- Native handbook container integration and optional xSkills casting adapter.
- Frame block definition, survival recipe, and the unchanged frame shape. Frame textures come from the base game; no custom frame texture files are required.
- All 34 original language files, including frame names, handbook text, warnings, contents tooltips, and casting details. The original guide definition is included as a reference for its frame section.
- Registration, configuration, Paxel mold behavior, and xSkills initialization source files as integration references. Their unrelated Paxel features should stay in the Paxel mod.
- Relevant frame, mixed-stack, rendering, tooltip, selection, handbook, casting, and configuration checks. The original test runner, fixtures, and project file are references; the copied subset is not independently runnable without adapting the runner and dependencies.
- Original project file, mod metadata, icon, license, README, TODO, and changelog for provenance and build references. The Paxel icon and metadata are not the new mod's final branding.

## Extraction checklist and design boundaries

The foundation below has been integrated. Gameplay validation, translation review, branding, and removal from Paxel Vanilla remain tracked in `TODO.md`.

1. Move the frame implementation into the active project with `moldframe` C# namespaces and the required global API imports. Register frame block/entity classes with distinct names; preserve the existing template files until deliberately integrating them.
2. Move frame assets into `assets/moldframe/`. Update frame identifiers, recipe output, creative category, shape references, translation keys, handbook links, and Harmony IDs. Preserve `paxelvanilla` identifiers that intentionally recognize optional Paxel molds; do not apply an unrestricted search-and-replace.
3. Keep Vanilla molds as the standalone baseline. Initially retain optional Paxel recognition and the existing two-/three-voxel stacking rules. Later introduce data-driven mold support as a separate change.
4. Keep Paxel mold creation, single-use configuration, and its `Paxel.Mold.SingleUse` rules in Paxel Vanilla. Do not copy the complete Paxel configuration or mining compatibility system into the new runtime. Use the copied files only to identify those boundaries.
5. Give the frame its own handbook description and optional Paxel links. Select the frame translation keys from the reference files rather than shipping all Paxel translations unchanged.
6. Initialize and dispose the optional xSkills casting adapter independently. Preserve its native XP/Smelter accounting and verify coexistence while the original Paxel mod still contains its own frame implementation.
7. Check the new project asset-copy/package setup, references, metadata, and icon; adapt the relevant automated checks to the new project.
8. Build and test the standalone mod, then test it alongside Paxel Vanilla and xSkills. Test multiplayer separately. Remove the original frame implementation from Paxel Vanilla only after the new mod is fully working and explicitly approved.

## Validation status

The original implementation passed 612 automated checks. GUI appearance for empty, Paxel, Vanilla, and mixed frames, persistence after save/load, and dropped-frame contents were confirmed in single-player gameplay. Multiplayer remains untested. These results describe the original Paxel implementation. The new standalone foundation has separately passed 198 automated checks and a Release publish; in-game validation remains pending.

No source files or shapes were removed or modified in the original Paxel repository during this extraction. No commit, push, or new Git repository initialization was performed.
