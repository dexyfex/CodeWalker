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
| `fix-invalid` | Resave every ybn and ydr. Overwrites the files |

All of them take `--path` (default: current directory) and `--search-pattern`. Escrowed files are skipped.

Publish for the server:

    dotnet publish CodeWalker.LinuxParser -c Release -r linux-x64 --self-contained
