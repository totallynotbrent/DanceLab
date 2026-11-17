# DanceLab

Practice room for learning Uma Musume concert dances from your own copy of the game. It replays the game's motion clips in a fixed mirrored view, so you can follow along like a dance tutorial video.

Built with Unity 2022.3, outputs a Windows x64 exe (ran under Wine here). Everything loads from your local game install at runtime; no game assets are bundled.

## Project structure

```
DanceLab/
  Assets/
    DanceLab/Runtime/       runtime C#, one concern per file
    DanceLab/Resources/     hand-written descriptors (cast, routine, formation, camera)
    Editor/                 editor-only build entry point
    Scenes/                 the practice room scene
  tools/                    python generators fed by the local install
  scripts/                  build and capture harness
  docs/                     setup notes and design notes
```

## Architecture

Data flows from your game install through the generator scripts into song data, which the runtime loads straight from the game's bundles at startup: motion clips, character prefabs, and the formation track drive the performers, while the fixed front camera presents the stage mirrored, the way a tutorial video is.

## License summary

No license chosen yet.
