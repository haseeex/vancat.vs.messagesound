# MessageSound Voice Packs · Visual Studio Extension

[English](README.en.md) | [简体中文](README.md)

Cute voice-pack sound effects for Visual Studio build, debug, and edit events. Supports switching between multiple voice packs and provides a visual voice pack management panel.

Works with Visual Studio 2022 (17.x) and Visual Studio 2026 (18.x).

## Screenshots

| Dark theme | Light theme |
| --- | --- |
| ![MessageSound voice pack panel (dark theme)](./docs/screenshots/panel-dark.png) | ![MessageSound voice pack panel (light theme)](./docs/screenshots/panel-light.png) |

> The extension version is shown at the top of the panel; the bottom bar shows the current sound, playback progress, and playback policy.

## Contents

- [Screenshots](#screenshots)
- [Features](#features)
- [Installation](#installation)
- [Usage](#usage)
- [Voice Packs](#voice-packs)
- [Event Keys](#event-keys)
- [Project Structure](#project-structure)
- [Building](#building)
- [License](#license)

## Features

- **Event sounds**: 19 events across debugging, building, and editing; each event can be configured with multiple audio variants played at random
- **Voice pack switching**: includes the built-in "童真大肥鱼" voice pack; import custom voice packs and switch by clicking or double-clicking in the panel, or use the menu to cycle to the next pack
- **Visual voice pack panel**:
  - Left voice pack list: avatar (`avatar.png` / `avatar.jpg` auto-detected, falls back to a gradient initials avatar), origin badge (Built-in / User / External reference), event and audio counts
  - Right details: large avatar, author, description, event coverage stats, voice pack folder
  - Event list: grouped by Debug / Edit / Build, with icons, shortcuts, line chips for each variant (click to preview), per-event mute switch, and a random preview button
  - Playback feedback: the currently playing event row is highlighted, with a "last played" line; the bottom playback bar shows the current sound, a progress bar with time, and the queue count
  - Extension version shown at the top of the panel
- **Playback policy**: choose how multiple events firing in a short time are handled (switchable at the bottom of the panel, saved automatically)
  - **Default**: play immediately, mixing with any sound still playing
  - **Queue**: enqueue the new sound and play it after the previous sound finishes
  - **Interrupt**: stop the currently playing sound and play the new one immediately
- **Preview exclusivity**: clicking a new preview stops the previous one (previews always take priority and play immediately)
- **Volume & toggle**: volume slider and master switch in the header; settings are saved automatically
- **Theme-aware**: colors follow the Visual Studio dark / light theme automatically
- **Mixing engine**: custom NAudio mixer supporting overlapping, seamless queueing, and interruption; decoded audio is cached

## Installation

1. Run [构建扩展.bat](./构建扩展.bat) (or build manually with Visual Studio's MSBuild) to generate `src\Vancat.MessageSound\bin\Debug\net472\Vancat.MessageSound.vsix`
2. Double-click the VSIX to install, or in Visual Studio use **Extensions > Manage Extensions > Install from VSIX**

You can also open [Vancat.MessageSound.sln](./Vancat.MessageSound.sln) directly in Visual Studio and press F5 to debug (experimental instance).

## Usage

- **Open the panel**: menu **Tools > MessageSound 语音 > 打开语音包面板**, or **View > Other Windows > MessageSound 语音包面板** (menu texts are currently in Chinese)
- **Quick toggle**: menu **Tools > MessageSound 语音 > 启用语音提示** (shows a check mark when enabled)
- **Switch voice pack**: select a pack on the left → "使用此语音包"; or double-click an item; or use the menu item "切换到下一个语音包"
- **Manage voice packs**: bottom-left buttons "导入语音包…", "刷新", "打开目录"; when an external pack is selected, "移除引用" appears on the right
- **Playback policy**: switch between "默认 / 队列 / 中断" at the bottom-right of the status bar; the choice is persisted to settings
- **Preview**: click the preview button on an event row or a line chip; clicking a new preview immediately stops the previous one

## Voice Packs

A voice pack is simply a folder containing one JSON config and some audio files (`.mp3` / `.wav` and other formats NAudio can decode).

### Folder locations

| Type | Location |
| --- | --- |
| Built-in voice packs | Embedded in the extension assembly; extracted on first run to `%LOCALAPPDATA%\Vancat\MessageSound\BuiltInPacks\` |
| User voice packs | `%LOCALAPPDATA%\Vancat\MessageSound\VoicePacks\<pack folder>\` (the panel's "打开目录" button opens it) |
| External reference | Panel "导入语音包…" picks a config JSON from any folder; only the reference is registered and files are not copied; "移除引用" removes only the reference, not the files |

User settings are stored in `%LOCALAPPDATA%\Vancat\MessageSound\settings.json`, where `playbackPolicy` selects the playback policy:

```json
{
  "playbackPolicy": "overlap"
}
```

| Value | Policy | Description |
| --- | --- | --- |
| `overlap` (default; `default` is accepted too) | Default | Play immediately, mixing with any sound still playing |
| `queue` | Queue | Wait for the previous sound to finish, then play the new one |
| `interrupt` | Interrupt | Stop the currently playing sound and play the new one immediately |

### Manifest format (recommended)

```json
{
  "name": "童真大肥鱼",
  "author": "vancat",
  "avatar": "./avatar.jpg",
  "description": "Voice pack description",
  "SoundsConfig": {
    "save": "save1.mp3,save2.mp3",
    "stepover": ["stepover1.mp3", "stepover2.mp3"],
    "build.start": "build.start1.mp3"
  }
}
```

- `name` / `author` / `description`: voice pack name, author, and description shown in the panel
- `avatar`: relative path of the avatar image; if the file does not exist (or the `avatar` field is omitted), the loader looks for `avatar.png / avatar.jpg / avatar.jpeg / avatar.bmp / avatar.gif` in the folder; otherwise a gradient initials avatar is displayed
- `SoundsConfig`: event key → audio file(s). The value can be a comma-separated string or an array of strings; relative paths are resolved against the folder containing the config JSON; missing audio files are skipped

### Minimal format

```json
{
  "save": "save1.mp3,save2.mp3",
  "find": "find1.mp3"
}
```

When the folder contains no `SoundsConfig`, this format is used automatically. It is suitable for packs that only map events to audio files without metadata (the name defaults to the folder name; avatars are still auto-detected).

### Transcript extraction

When an audio file is named like `stepover1童心大肥鱼-2026-12-17-17-01-咦？跳过这一行～.mp3`, the panel extracts the part after the timestamp ("咦？跳过这一行～") as the line shown in the UI. If the name does not match that pattern, the file name is shown directly.

## Event Keys

| Group | Key | Event | Shortcut |
| --- | --- | --- | --- |
| Debug | `start` | Start debugging | F5 |
| Debug | `continue` | Continue | F5 (while debugging) |
| Debug | `breakpoint` | Breakpoint | F9 |
| Debug | `stepover` | Step over | F10 |
| Debug | `stepinto` | Step into | F11 |
| Debug | `stepout` | Step out | Shift+F11 |
| Debug | `step` | Step complete (generic) | — |
| Debug | `restart` | Restart debugging | Ctrl+Shift+F5 |
| Debug | `stop` | Stop debugging | Shift+F5 |
| Debug | `exception` | Exception | — |
| Edit | `apply` | Apply code changes (hot reload) | Alt+F10 |
| Edit | `save` | Save | Ctrl+S |
| Edit | `find` | Find | Ctrl+F |
| Edit | `undo` | Undo | Ctrl+Z |
| Edit | `cut` | Cut | Ctrl+X |
| Edit | `paste` | Paste | Ctrl+V |
| Build | `build.start` | Build started | Ctrl+Shift+B |
| Build | `build.onsuccess` | Build succeeded | — |
| Build | `build.onfail` | Build failed | — |

### Trigger rules

- Pressing F10 / F11 / Shift+F11 fires the command event `stepover` / `stepinto` / `stepout` first, and the subsequent debugger `step` callback is suppressed to avoid overlapping sounds; `step` only plays when there is no corresponding command
- `continue` only plays during an active debug session (otherwise F5 plays `start`)
- For 1.5 seconds after `restart`, the following `stop` / `start` events are suppressed to avoid overlapping sounds
- The same event repeated within 120 ms only plays once
- Preview and mute are independent: muting an event in the panel does not prevent previewing its clips
- Previews always use "interrupt" semantics: clicking a new preview stops the previous preview and any currently playing event sound
- Event sounds follow the current playback policy: default mixes immediately, queue waits for previous sounds to finish, interrupt immediately replaces the current audio

## Project Structure

```
vancat.vs.messagesound/
├─ Resource/语音包_童真大肥鱼/     Built-in voice pack sources (embedded into the assembly at build time)
├─ src/Vancat.MessageSound/
│  ├─ MessageSoundPackage.cs        AsyncPackage: initializes services, registers menus
│  ├─ MessageSound.vsct             Tools submenu / View > Other Windows
│  ├─ source.extension.vsixmanifest
│  ├─ Services/
│  │  ├─ EventCatalog.cs            Event catalog (key, title, icon, shortcut, accent color)
│  │  ├─ VoicePack.cs               Voice pack / audio clip models
│  │  ├─ VoicePackLoader.cs         Manifest / minimal format parsing, avatar resolution, transcript extraction
│  │  ├─ VoicePackLibrary.cs        Discovery and management of built-in / user / external packs
│  │  ├─ BuiltInPackExtractor.cs    Extracts embedded built-in packs to the local folder
│  │  ├─ SettingsStore.cs           settings.json read/write
│  │  ├─ SoundEngine.cs             NAudio mixing engine (overlap / queue / interrupt, decode cache, playback progress)
│  │  ├─ MessageSoundService.cs     Playback rules, debouncing, state events
│  │  └─ VsEventWatcher.cs          Debug / build / DTE command event listeners
│  ├─ ToolWindows/VoicePanelToolWindow.cs
│  ├─ Views/                        WPF management panel, theme palette, avatar helper, view models
│  └─ Resources/Icon.png            Extension icon
├─ 构建扩展.bat
└─ Vancat.MessageSound.sln
```

## Building

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe" `
  "A:\IDE_VC\vancat.vs.messagesound\src\Vancat.MessageSound\Vancat.MessageSound.csproj" `
  /restore /t:Rebuild /p:Configuration=Debug /v:m /nologo
```

- Requires Visual Studio's own MSBuild (`dotnet build` cannot produce a VSIX)
- Output: `src\Vancat.MessageSound\bin\Debug\net472\Vancat.MessageSound.vsix`
- The built-in voice pack is embedded as assembly resources (avoiding non-ASCII file names being escaped by OPC when packing the VSIX) and extracted to the local folder on first run by `BuiltInPackExtractor`

## License

This project is licensed under the **Apache License 2.0**. See [LICENSE](./LICENSE) and [NOTICE](./NOTICE).

- Author: vancat · <https://github.com/haseeex>
- Redistributions (including modified works and VSIX / binary distributions) must retain `LICENSE` and `NOTICE`, and must not remove the author / GitHub info in `NOTICE`
- Modified files must carry prominent notices stating that they were changed (Apache-2.0 section 4)
- Please keep the attribution and repository link when reusing the source or derivative works
