# MightyOaks

![Icon](https://raw.githubusercontent.com/lailoken/MightyOaks/main/icon.png)

A Valheim mod that makes a random share of trees (and the Plains stone columns) significantly larger and more majestic. Started with Oaks; now covers every full-size tree in the game.

## Official downloads

MightyOaks is published only by **lailoken**, under the same name on every site:

- **Hexium:** team `lailoken`, [valheim.hexium.gg/mods/lailoken/MightyOaks](https://valheim.hexium.gg/mods/lailoken/MightyOaks)
- **Thunderstore:** team `lailoken`, [thunderstore.io/c/valheim/p/lailoken/MightyOaks](https://thunderstore.io/c/valheim/p/lailoken/MightyOaks/)
- **Nexus Mods:** [nexusmods.com/valheim/mods/3269](https://www.nexusmods.com/valheim/mods/3269)
- **GitHub releases:** [github.com/lailoken/MightyOaks/releases](https://github.com/lailoken/MightyOaks/releases)

## Features

- **Scalable objects:** Per-category chance (0–100) to scale, for every full-size tree type and the Plains stone columns (see the table below). 0 = that category is off. Small variants (saplings, small firs/beeches, etc.) are never scaled.
- **Biome-aware categories:** Trees that share a prefab across biomes get one option per biome (birch in Meadows vs Plains, firs in Black Forest vs Mountains). The biome is derived from the world seed, so server and clients always agree.
- **More resources from bigger trees:** With **ScaleDrops** on, a scaled tree that can still be broken drops resources in proportion to its height (1.5× tall = 1.5× drops, linear, not by volume). This carries over to the logs, half-logs and stump it leaves behind.
- **Configurable scaling:** Min/max scale and exponent control size distribution; default scale range 1.0x–10.0x.
- **Invulnerability:** Trees/objects at or above **InvulnerabilityThreshold** scale become invulnerable. Set threshold to max (scale max + 1) to disable.
- **Spawn protection:** No scaling within **SpawnProtectionRadius** of world center (default 300). Set 0 to allow everywhere.
- **Persistent:** Scale is saved in world data (ZDO). Set when the object is first loaded by the server/host (owner).
- **Version enforcement:** Uses [Jötunn](https://valheim.thunderstore.io/package/ValheimModding/Jotunn/) for server/client mod compatibility. Servers kick clients without the mod or with an incompatible version (major.minor must match).
- **Config sync:** All settings are synced server → clients via Jötunn (admin-only config); server is master.

## How scaling works

Each object is handled in two steps, the first time it loads with its category enabled:

1. **Is it scaled?** A roll against the category's chance (e.g. `ChanceScaleOak = 15` → 15% of oaks).
2. **How big?** If picked, a random size between **MinScale** and **MaxScale**, shaped by **ScaleExponent**.

Both rolls come from the world seed and the object's position, so they look random but are the same for every player and every time you visit. The result is saved in the world, so a tree never changes size afterwards, and changing a chance later only affects objects that haven't been loaded yet.

### Picked doesn't mean huge

**ScaleExponent** (default 3) makes small sizes much more common than large ones. With the defaults (1×–10×, exponent 3), this is how picked objects turn out:

| Size of a picked object | Share |
| :--- | :--- |
| under 1.5× | 38% |
| 1.5× – 2× | 10% |
| 2× – 5× | 28% |
| 5× – 8× | 16% |
| 8× – 10× | 8% |

Half of all picked objects end up under about 2×. Vanilla Valheim already varies object sizes (oaks 0.8–1.0×, Plains stone columns 0.8–1.3×), and a picked object's size replaces that natural variation. So a picked object at 1.2× can look just like an unpicked one. At `ChanceScaleOak = 15`, roughly **8% of oaks end up at 2× or more and 4% at 5× or more**, even though 15% are "scaled".

- For fewer modest trees and more giants, lower **ScaleExponent** (1 = every size equally likely) or raise **MinScale**.
- To make every picked object clearly bigger, raise **MinScale** (e.g. 2).

### Size is in every direction

Scaling applies to height, width and depth alike. A 2× tree is twice as tall but covers 4× the ground and has 8× the volume. Objects that are already big look enormous quickly: a Plains stone column is about 44 m tall, so at 3× it's about 130 m, while a 3× oak is about 75 m.

### Toughness, invulnerability and drops

- **ScaleToughness:** health grows with roughly scale².
- **InvulnerabilityThreshold** (default 2): objects at or above this scale can't be cut down or mined.
- **ScaleDrops:** objects below the threshold drop resources in proportion to their scale (linear: 1.5× → 1.5× drops), including the logs and stump a felled tree leaves.

### Fixed in 1.3.0: trees looked normal on first visit

Before 1.3.0, objects in areas being generated for the first time (land you had never been near) were shown at normal size. They only appeared scaled after the area was reloaded, for example after leaving and coming back. The saved sizes were always correct; only the first display was wrong. This mostly showed when exploring or teleporting into new territory, which made scaling look much rarer than configured.

### Persistence and “permanent” display

Scale is stored in the world save (ZDO key `OakScaleFactor`). **Valheim does not apply ZDO scale to vegetation when loading**; it only applies position/rotation. So when you load the world **without** the mod, trees will appear at default size even though the scale value is in the save. To see scaled trees you must have the mod installed when playing. "Permanent without mod" isn't possible unless Valheim adds support for applying saved scale to vegetation.

## Installation

1. Install [BepInEx for Valheim](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/).
2. Install [Jötunn](https://valheim.thunderstore.io/package/ValheimModding/Jotunn/) (required for version check and config sync).
3. Extract the `MightyOaks` folder into `BepInEx/plugins/`.

## Configuration

The configuration file is generated after the first run at `BepInEx/config/com.lailoken.mightyoaks.cfg`.

| Setting | Default | Description |
| :--- | :--- | :--- |
| **ChanceScaleOak** | 15 | Chance (0–100) to scale Oak trees. 0 = off. |
| **ChanceScaleAshlandsOaks** | 5 | Chance (0–100) to scale Ashlands burnt oaks (AshlandsTree6, AshlandsTree6_big). 0 = off. |
| **ChanceScalePlainsStoneColumns** | 0 | Chance (0–100) to scale Plains stone columns (HeathRockPillar). 0 = off. (10% recommended)|
| **ChanceScaleSwampAncientTrees** | 0 | Chance (0–100) to scale Swamp ancient trees (SwampTree2). 0 = off. (1% recommended)|
| **ChanceScaleMistlandsTrees** | 0 | Chance (0–100) to scale Mistlands trees (Yggdrasil shoots: YggaShoot1–3). 0 = off. (1% recommended) |
| **ChanceScaleMeadowsBeech** | 0 | Meadows beech (Beech1). Dense: ~1% recommended. |
| **ChanceScaleMeadowsBirch** | 0 | Birch (Birch1, Birch2, Birch1_aut, Birch2_aut) growing in the Meadows. Dense: ~1% recommended. |
| **ChanceScalePlainsBirch** | 0 | The same birch prefabs growing in the Plains. Dense: ~1% recommended. |
| **ChanceScaleBlackForestFirs** | 0 | Firs (FirTree) growing in the Black Forest. Dense: ~1% recommended. |
| **ChanceScaleBlackForestPines** | 0 | Pines (Pinetree_01) growing in the Black Forest. Dense: ~1% recommended. |
| **ChanceScaleMountainFirs** | 0 | Firs (FirTree) growing in the Mountains. Dense: ~1% recommended. |
| **ChanceScaleSwampTrees** | 0 | Choppable swamp trees that drop ancient bark (SwampTree1). Dense: ~1% recommended. |
| **ChanceScaleAshlandsScorchedTrees** | 0 | Ashlands scorched trees (AshlandsTree1, 3, 4, 5). Dense: ~1% recommended. |
| **ChanceScaleDeepNorthTimberStraight** | 0 | Deep North straight timber pines (Pinetree_Snow). Dense: ~1% recommended. |
| **ChanceScaleDeepNorthTimberBent** | 0 | Deep North bent timber pines (SnowFirTree, SnowFirTree 2). Dense: ~1% recommended. |
| **ChanceScaleDeepNorthTimberDead** | 0 | Deep North dead timber pines (Pinetree_Snow_dead). Dense: ~1% recommended. |
| **MinScale** | 1.0 | Minimum random scale factor (range 0.1–20). |
| **MaxScale** | 10.0 | Maximum random scale factor (range 0.1–20). |
| **ScaleExponent** | 3.0 | Exponent for scale distribution. 1.0 = linear; higher = large scales rarer. |
| **ScaleToughness** | true | If true, health scales with size (roughly scale²). |
| **ScaleDrops** | true | If true, breakable scaled trees drop resources linearly with their scale, including from their logs, half-logs and stump. |
| **InvulnerabilityThreshold** | 2.0 | Scale ≥ this → invulnerable. Range 0 to 21 (scale max+1); set to 21 to disable. |
| **SpawnProtectionRadius** | 300 | Radius from world center where no scaling. Set 0 to allow everywhere. |
| **LogVegetationCatalog** | false | Debug: on world load, log every world-generation vegetation entry (prefab, biome, size, components). Useful for finding prefab names. |

New chances in 1.3.0 all default to 0, so upgrading changes nothing until you turn them on. Note that a tree's scale is decided the first time it loads with its category enabled; trees already seen keep their stored scale.

## Changelog

- **1.3.0**: Fix trees in freshly generated zones showing at normal size until the zone was reloaded (world generation re-applied the vanilla random scale after MightyOaks; health is now also applied only once per instance). New categories, all off by default: Meadows beech, Meadows and Plains birch, Black Forest firs and pines, Mountain firs, Swamp trees (SwampTree1), Ashlands scorched trees, Deep North timber pines (straight, bent, dead). Scaled trees drop resources linearly with their scale (ScaleDrops), including their logs and stump. Debug option LogVegetationCatalog. Requires Jotunn 2.30.3 and BepInExPack 5.4.2360 (Valheim 1.0). Existing 1.2 worlds and configs load as before (saved tree sizes are kept). Multiplayer: server and all players need 1.3.0 (1.2 and 1.3 can't be mixed).
- **1.2.1**: Fix Valheim 1.0 test build crash (`StringExtensionMethods.GetStableHashCode` removed). Inlined Valheim's stable hash algorithm so ZDO keys and existing saves remain identical. Compatible with 1.2.0 clients (major.minor match).
- **1.2.0**: Deterministic scale from world seed + position; only write to ZDO when world seed is available. Chance-based options per category (ChanceScaleOak, ChanceScaleAshlandsOaks, ChanceScalePlainsStoneColumns, ChanceScaleSwampAncientTrees, ChanceScaleMistlandsTrees); 0 = off. Removed Enabled and scale-on bools. Invulnerability via InvulnerabilityThreshold only (range 0 to scale max+1; set max to disable). Scale Ashlands oaks (AshlandsTree6, 6_big), Plains columns (HeathRockPillar), Swamp ancient trees (SwampTree2), Mistlands trees (YggaShoot1–3). Spawn protection radius (default 300). Jötunn config sync; server-side mod check for clients without Jötunn.
- **1.1.4**: Fixed broken icon link in README for Thunderstore.
- **1.1.3**: Switched to direct RPC handshake for reliable version checking during connection.
- **1.1.2**: Improved server validation stability and fixed disconnects for valid clients.
- **1.1.1**: Fixed handshake connection issues for valid clients.
- **1.1.0**: Added server-side version enforcement. Clients without the mod will be kicked.
- **1.0.0**: Initial release.

## License

MIT. See [LICENSE](LICENSE).
