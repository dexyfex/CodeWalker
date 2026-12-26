# CodeWalker.LinuxParser

Command line tool for checking and fixing the streamed assets (ydr, ydd, yft, ytd, ybn, ytyp, ymap) of a FiveM server.
Runs on Linux and Windows. Moved here from the separate CodeWalkerLinuxParser project.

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

All of them take `--path` (default: current directory) and `--search-pattern`. Escrowed files are skipped.

`check-bounds` exits with 1 when it finds broken collisions, not for slow ones. A BVH is slow when searching it
is estimated to cost more than `--threshold` (default 1.3) times what it would after resaving.

Publish for the server:

    dotnet publish CodeWalker.LinuxParser -c Release -r linux-x64 --self-contained
