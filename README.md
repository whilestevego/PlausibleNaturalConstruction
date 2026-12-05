# Plausible Natural Construction

An Oxygen Not Included mod. It adds a natural tile and a natural backwall to the build menu. Both are built from soil or ice only. When construction finishes, the building becomes a natural cell or a natural backwall of its material.

The idea comes from [Natural Construction](https://steamcommunity.com/sharedfiles/filedetails/?id=3749231019) by Sgt_Imalas. This mod shares none of its code or art. The code is a clean-room implementation, written from the spec in `docs/clean-room-spec.md` and the game's own code.

## Build

Run `dotnet build -c Release`. The build copies the mod into the game's `mods/Local` directory.

## Art

The animations in `anim/assets/` are made from the game's own art. The animation and build files are the game's farm tile and wall files, unchanged. The textures put the dirt clod from the game's dirt debris sprite in place of the farm tile art, and on the wall panels.

To make them again, run `python tools/make_textures.py`. The script reads the game's files. It needs UnityPy, Pillow, NumPy and SciPy.

## License

The code is under the MIT license. See `LICENSE`. The art in `anim/assets/` is made from Klei's art for Oxygen Not Included, and Klei keeps its rights to that art.
