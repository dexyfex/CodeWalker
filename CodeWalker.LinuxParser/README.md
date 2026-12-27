# CodeWalker.LinuxParser

Command line tool for checking and fixing the streamed assets (ydr, ydd, yft, ytd, ybn, ytyp, ymap) of a FiveM server.
Runs on Linux and Windows. Moved here from the separate CodeWalkerLinuxParser project.

With the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), install it as a .NET tool:

    dotnet tool install -g Tedeapolis.CodeWalker.LinuxParser
    dotnet tool update -g Tedeapolis.CodeWalker.LinuxParser
    cwparser check-bounds --path resources

Without the SDK, use the standalone version, `cwparser-linux-x64` or `cwparser-win-x64.exe` from the
[newest release](https://github.com/niekschoemaker/CodeWalker/releases/latest). It updates itself:

    curl -fL https://github.com/niekschoemaker/CodeWalker/releases/latest/download/cwparser-linux-x64 -o cwparser
    chmod +x cwparser
    ./cwparser update

Once a day it looks for a new version, and says so the next time it starts. It doesn't when the output goes to a file
or another program, in CI, or with `CWPARSER_NO_UPDATE_CHECK=1`.

| Command | |
|---|---|
| `memory-usage` | Memory use per model and texture file |
| `poly-count` | Vertex and polygon counts per model |
| `actual-poly-count` | The same, multiplied by how often ymaps and MLOs place each model |
| `lod-distances` | LOD distances of the archetypes in ytyps |
| `find-entity <name or hash>` | Which ymaps and ytyps place an entity |
| `extract-files` | Export textures to dds, by default only the problematic ones |
| `pack-files` | Put the exported dds files back into their ytd, ydd and yft |
| `check-bounds` | Collisions with a broken or slow BVH, that are worth resaving. Doesn't change any files |
| `fix-invalid` | Resave every ybn and ydr. Overwrites the files |
| `update` | Update the standalone version. With `--check` it only tells whether there's a new one |

All of them but `update` take `--path` (default: current directory) and `--search-pattern`. Escrowed files are skipped.

`check-bounds` exits with 1 when it finds broken collisions, not for slow ones. A BVH is slow when searching it
is estimated to cost more than `--threshold` (default 1.3) times what it would after resaving.
