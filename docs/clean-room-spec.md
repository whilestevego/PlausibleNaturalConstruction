# Plausible Natural Construction: behaviour spec

Write an Oxygen Not Included mod in C#. Put all the code in `Mod.cs` in this directory. The project file, `mod.yaml` and `mod_info.yaml` are ready.

## What the mod does

The mod adds two buildings. Duplicants build them like any other building. When construction finishes, the game does not create a building. The cell becomes natural terrain of the delivered material instead.

### Natural Tile

- ID: `NC_NaturalTile`. Keep this ID, so that saves from an older version still load.
- Animation: `nc_natural_tile_kanim`. Its animation states are `off`, `on`, `place` and `ui`.
- Size: 1 × 1. It goes where the game's regular Tile goes. Use the game's `TileConfig` as the model for placement and layers.
- Construction mass: 100 kg. Construction time: 30 seconds.
- When construction finishes, the cell becomes a natural solid cell of the delivered element. It gets the total delivered mass, the temperature of the delivered material and its germs.
- Before the cell becomes solid, move any loose items in the cell to an open neighbouring cell. Do not move duplicants.
- Give each moved item a small upward push, so it pops out of the cell and then falls under gravity.

### Natural Backwall

- ID: `NC_NaturalBackwall`. Keep this ID too.
- Animation: `nc_natural_backwall_kanim`. Its animation states are `off` and `place`.
- Size: 1 × 1. It goes where the game's Exterior Wall (`ExteriorWallConfig`) goes, and it can replace an existing backwall the same way. Use `ExteriorWallConfig` as the model for placement and layers.
- Construction mass: 100 kg. Construction time: 30 seconds.
- When construction finishes, the cell gets a natural backwall of the delivered element, with the delivered mass and temperature.

### Both buildings

- Allowed materials (element IDs): Dirt, Clay, Sand, Regolith, CrushedRock, ToxicSand, Mud, ToxicMud, Ice, Snow, DirtyIce, BrineIce, CrushedIce. A construction uses one of these, chosen by the player. No other material is allowed.
- Build menu: in the Base category. Put the tile after Tile, and the backwall after ExteriorWall.
- Research: both unlock with the `FarmingTech` technology.
- Strings: the names are "Natural Tile" and "Natural Backwall". Write a short description and effect text for each.
- In sandbox instant build, the game can create the completed building directly. If that happens, the completed building turns itself into the natural cell or backwall and removes itself.

## Technical constraints

- Target `netstandard2.1`. Use only the references in the project file. Harmony is available as `0Harmony.dll`. Do not add packages.
- The build must have no errors and no warnings. Build with `~/.dotnet/dotnet build -c Release` (set `DOTNET_ROOT=~/.dotnet`).
- To learn the game's API, decompile the game's own `Assembly-CSharp.dll` with `~/.dotnet/tools/ilspycmd` (set `DOTNET_ROLL_FORWARD=Major`). The DLL is in the `GameManaged` directory named in the project file. Classes worth reading include `Constructable`, `BuildingTemplates`, `TileConfig`, `ExteriorWallConfig`, `SimMessages`, `ModUtil`, `Techs` and `Pickupable`.

## Comments

- Write doc comments (`///`) only where they say something the name does not.
- Write an inline comment only for a hazard or mechanism that the code does not show. Keep it to one or two full sentences.
- Use American English and plain words. Do not use dashes.
