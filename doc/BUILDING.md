# Building

You need:

- [Godot 4.8, .NET edition](https://godotengine.org/download)
- [.NET SDK 10](https://dotnet.microsoft.com/download)

Open the folder in Godot and press F5, or from a terminal:

```
dotnet build pharaoh.csproj
godot --headless --import --path .
godot --path .
```

The first run asks for the folder of the original game. Once it is chosen, the editor shows the original graphics too:
the scenes only keep `vfs://` addresses. See the [VFS plugin](../addons/vfs_plugin/README.md).

## Tests

```
dotnet test tests/Core.Tests
PHARAOH_DIR=/path/to/Pharaoh tests/smoke/run.sh
```

The first ones test the simulation and need no game files. The others go through the screens and do need them.

A change that is not meant to change the behaviour, such as a refactor, can be checked with a single command:

```
PHARAOH_DIR=/path/to/Pharaoh PHARAOH_SAVES=/path/to/saves tests/check.sh <base>
```

`<base>` is the commit to compare with, which must have `tests/Golden`. It runs both kinds of tests, and also
[`golden.sh`](../tests/golden.sh): `same` fails if the saved games or the events of some cities differ from those of
`<base>` after some months, and `time` fails if a step of the simulation takes more than 5% longer. `PHARAOH_SAVES`
is optional: it adds your own saved games to the missions, and they are only read.

## Packages

With the export templates of Godot installed:

```
mkdir -p build/linux && godot --headless --path . --export-release Linux build/linux/pharaoh
packaging/appimage.sh build/linux build/pharaoh-linux-x86_64.AppImage
```

The other presets are `Windows` and `macOS`. [The workflow](../.github/workflows/build.yml) does the same for each
pull request, and publishes a new version when it is merged.

## Where things are

| Folder | What it has |
|--------|-------------|
| `core/` | File formats and the simulation of the city, in plain C#, without Godot |
| `Scripts/`, `Ui/` | The screens, the map and the sound, in Godot |
| `addons/vfs_plugin/` | Reads the original graphics, fonts and sounds from the folder of the game |
| `tests/` | Unit tests and tests of the screens |

Never commit files of the original game, or anything made from them.
