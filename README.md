# Mold Frame

Mold Frame is a standalone Vintage Story mod by Mandikor. It lets you stack fired tool and ingot molds in an iron frame and pour into each mold individually. Version **0.2.2** targets Vintage Story **1.22.8** and .NET 10.

[Mold Frame on the Vintage Story ModDB](https://mods.vintagestory.at/show/mod/82422) · [Download v0.2.2 from GitHub Releases](https://github.com/Mandikor/Vintage.Story.MoldFrame/releases/tag/v0.2.2)

| Frame | Stack height | Capacity with two-voxel molds |
| --- | ---: | ---: |
| S | 6 voxels | 3 |
| M | 12 voxels | 6 |
| L | 24 voxels | 12 |
| XL | 36 voxels | 18 |

Frames accept compatible vanilla and modded tool molds with a centered 14 × 14 voxel footprint, and fired vanilla ingot molds. Up to four ingot molds fit on one three-voxel layer. Ingot and tool mold layers can share a frame in any order as space permits. Each mold retains its clay color, metal capacity, casting output and reuse rules.

## Using a frame

- Right-click with a compatible fired mold to insert it. Ingot molds fill the first available slot on an existing ingot layer before starting a new layer.
- Hold **Shift** and right-click the desired cavity with a crucible. Start a new pour to fill another cavity.
- Right-click a full, hardened mold with an empty active hand slot to collect its cast.
- Hold **Ctrl** and right-click with an empty active hand slot to remove an empty, cool mold. The molds above it slide down.

The selected mold is outlined in orange. Hot molds can damage players touching the frame. Rain cools the topmost layer and may shatter exposed molds through thermal shock.

Survival recipes craft all four sizes and let you combine or split frames. Empty frames stack up to four. Breaking a frame preserves its molds and their contents. The inventory, dropped item and first- and third-person held models show the stored molds. Frame overviews group ingot molds by their displayed casting state. Target a placed mold to inspect its individual fill and temperature. The in-game handbook includes a guide and links eligible molds to the frame.

## Optional integrations

| Mod | Supported behavior |
| --- | --- |
| Carry On | Carry all sizes in your hands or S, M and L on your back. Larger frames slow movement more. Hot contents block pickup, and frames follow the player's facing when set down. |
| xSkills Fork | Casting XP and the Smelter bonus. Metal saved by the bonus remains in the crucible, including on the final pour. |
| Null Skills | Metalworking XP while pouring and the Smelter bonus. |
| Prosequor | Metalworking XP for the caster when a full tool mold hardens. |
| Ardyn Leveling | Foundry XP for the caster when a tool head is collected from a framed mold, verified in Survival with 1.0.87. Metal savings, faster pouring and cooling protection were verified with 1.0.81. |
| Wear and Tear | Tool mold wear on cast collection. Durability is tracked per mold and shown as a percentage in the frame. Worn-out molds break individually. Tested with 1.6.1, including removal, reinsertion and transport. |

Vanilla and compatible third-party molds, including eligible Paxel Vanilla molds, use the same fit check. The integrations are optional. Mold Frame's only declared dependency is Vintage Story.

## Source layout

The public source tree contains the C# source in `moldframe/src/`, game assets in `moldframe/assets/`, the mod icon and the mod metadata. Building requires a local .NET 10 project with references to the installed Vintage Story assemblies.

See [CHANGELOG.md](CHANGELOG.md) for changes, [TODO.md](TODO.md) for outstanding validation and [LICENSE.txt](LICENSE.txt) for the MIT license.
