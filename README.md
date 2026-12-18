# MessageSound 语音包 · Visual Studio 扩展

[简体中文](README.md) | [English](README.en.md)

为 Visual Studio 的构建、调试与编辑事件配上可爱的语音包提示音。支持多语音包切换，并提供一个可视化语音包管理面板。

适用于 Visual Studio 2022 (17.x) 与 Visual Studio 2026 (18.x)。

## 界面预览

| 深色主题 | 浅色主题 |
| --- | --- |
| ![MessageSound 语音包管理面板（深色主题）](./docs/screenshots/panel-dark.png) | ![MessageSound 语音包管理面板（浅色主题）](./docs/screenshots/panel-light.png) |

> 面板顶部显示扩展版本号；底部状态栏显示当前播放内容、播放进度条与播放策略。

## 目录

- [界面预览](#界面预览)
- [功能特性](#功能特性)
- [安装](#安装)
- [使用](#使用)
- [语音包](#语音包)
- [事件键](#事件键)
- [项目结构](#项目结构)
- [构建](#构建)

## 功能特性

- **事件语音**：调试、构建、编辑共 19 个事件，每个事件可配置多个音频变体，随机播放
- **语音包切换**：内置「童真大肥鱼」语音包；支持导入自定义语音包，面板点击或双击即可切换，菜单里也可快速切到下一个
- **可视化语音包面板**：
  - 左侧语音包列表：头像（`avatar.png` / `avatar.jpg` 自动识别，无头像时回退为首字渐变头像）、来源徽标（内置 / 用户 / 外部引用）、事件与音频数量
  - 右侧详情：大头像、作者、简介、事件覆盖率统计、语音包目录
  - 事件列表：按 调试 / 编辑 / 构建 分组，显示图标、快捷键、每个变体的台词芯片（点击试听）、单独静音开关、随机试听按钮
  - 播放反馈：正在播放的事件行会高亮，并显示「最近播放」台词；面板底部有播放状态栏（当前播放内容、播放进度条与时间、队列数量）
  - 面板顶部显示扩展版本号
- **播放策略**：短时间内多个事件触发时可选择三种策略（面板底部切换，配置自动保存）
  - **默认**：直接播放，与之前的声音叠加
  - **队列**：等前面的音频播放完毕后再播放新的
  - **中断**：中断正在播放的音频，立即播放新的
- **试听互斥**：试听时点击新的语音会停掉旧的试听（试听始终优先、立即播放）
- **音量与开关**：顶部滑块调节音量，总开关控制是否启用；配置自动保存
- **适配主题**：界面配色跟随 Visual Studio 深色 / 浅色主题自动切换
- **混音引擎**：基于 NAudio 自研混音器，支持多声音叠加、无缝队列与中断，缓存解码结果

## 安装

1. 运行 [构建扩展.bat](./构建扩展.bat)（或手动用 VS 的 MSBuild 构建），生成 `src\Vancat.MessageSound\bin\Debug\net472\Vancat.MessageSound.vsix`
2. 双击 VSIX 安装，或在 VS 中「扩展 > 管理扩展 > 从 VSIX 安装」

也可以在 Visual Studio 里直接打开 [Vancat.MessageSound.sln](./Vancat.MessageSound.sln) 按 F5 调试（实验实例）。

## 使用

- **打开面板**：菜单 **工具 > MessageSound 语音 > 打开语音包面板**，或 **视图 > 其他窗口 > MessageSound 语音包面板**
- **快速开关**：菜单 **工具 > MessageSound 语音 > 启用语音提示**（带勾选状态）
- **切换语音包**：面板左侧选中语音包 →「使用此语音包」；或双击列表项；或菜单「切换到下一个语音包」
- **管理语音包**：面板左下角可「导入语音包…」「刷新」「打开目录」，选中外部引用的语音包时右侧会出现「移除引用」
- **播放策略**：面板底部状态栏右侧可在「默认 / 队列 / 中断」之间切换，选择会持久化到设置中
- **试听**：点击事件行的试听按钮或台词芯片试听，点击新的试听会立刻停掉上一个

## 语音包

一个语音包就是一个目录，包含一个 JSON 配置和若干音频文件（支持 `.mp3` / `.wav` 等 NAudio 能解码的格式）。

### 目录位置

| 类型 | 位置 |
| --- | --- |
| 内置语音包 | 嵌入在扩展程序集中，首次运行释放到 `%LOCALAPPDATA%\Vancat\MessageSound\BuiltInPacks\` |
| 用户语音包 | `%LOCALAPPDATA%\Vancat\MessageSound\VoicePacks\<语音包目录>\`（面板「打开目录」可直接打开） |
| 外部引用 | 面板「导入语音包…」选择任意目录里的配置 JSON，只登记引用、不复制文件；「移除引用」只删登记不删文件 |

用户设置保存在 `%LOCALAPPDATA%\Vancat\MessageSound\settings.json`，其中 `playbackPolicy` 对应播放策略：

```json
{
  "playbackPolicy": "overlap"
}
```

| 值 | 策略 | 说明 |
| --- | --- | --- |
| `overlap`（默认，等同 `default`） | 默认 | 直接播放，与之前的声音叠加 |
| `queue` | 队列 | 前面的音频播放完毕后再播放新的 |
| `interrupt` | 中断 | 中断正在播放的音频，立即播放新的 |

### 清单格式（推荐）

```json
{
  "name": "童真大肥鱼",
  "author": "vancat",
  "avatar": "./avatar.jpg",
  "description": "语音包简介",
  "SoundsConfig": {
    "save": "save1.mp3,save2.mp3",
    "stepover": ["stepover1.mp3", "stepover2.mp3"],
    "build.start": "build.start1.mp3"
  }
}
```

- `name` / `author` / `description`：语音包的名称、作者与简介，显示在面板中
- `avatar`：头像文件相对路径；文件不存在（或没写 `avatar` 字段）时会自动寻找目录下的 `avatar.png / avatar.jpg / avatar.jpeg / avatar.bmp / avatar.gif`，都没有则显示首字渐变头像
- `SoundsConfig`：事件键 → 音频文件。值可以是逗号分隔的字符串，也可以是字符串数组；相对路径相对于配置 JSON 所在目录；找不到的音频文件会被跳过

### 精简格式

```json
{
  "save": "save1.mp3,save2.mp3",
  "find": "find1.mp3"
}
```

目录里没有 `SoundsConfig` 时自动按这种格式解析，适合只需要配置事件与音频文件、不需要元信息的语音包（名称取目录名，头像仍会自动识别）。

### 台词提取

音频文件名形如 `stepover1童心大肥鱼-2026-12-17-17-01-咦？跳过这一行～.mp3` 时，面板会自动截取时间戳之后的部分「咦？跳过这一行～」作为台词显示；不匹配该格式时直接显示文件名。

## 事件键

| 分组 | 键 | 说明 | 快捷键 |
| --- | --- | --- | --- |
| 调试 | `start` | 开始调试 | F5 |
| 调试 | `continue` | 继续执行 | F5（调试中） |
| 调试 | `breakpoint` | 断点 | F9 |
| 调试 | `stepover` | 单步跳过 | F10 |
| 调试 | `stepinto` | 单步进入 | F11 |
| 调试 | `stepout` | 单步跳出 | Shift+F11 |
| 调试 | `step` | 单步完成（通用） | — |
| 调试 | `restart` | 重新启动调试 | Ctrl+Shift+F5 |
| 调试 | `stop` | 停止调试 | Shift+F5 |
| 调试 | `exception` | 异常 | — |
| 编辑 | `apply` | 应用代码更改（热重载） | Alt+F10 |
| 编辑 | `save` | 保存 | Ctrl+S |
| 编辑 | `find` | 查找 | Ctrl+F |
| 编辑 | `undo` | 撤销 | Ctrl+Z |
| 编辑 | `cut` | 剪切 | Ctrl+X |
| 编辑 | `paste` | 粘贴 | Ctrl+V |
| 构建 | `build.start` | 开始构建 | Ctrl+Shift+B |
| 构建 | `build.onsuccess` | 构建成功 | — |
| 构建 | `build.onfail` | 构建失败 | — |

### 触发规则

- 按 F10 / F11 / Shift+F11 时，命令事件会先触发 `stepover` / `stepinto` / `stepout`，随后调试器回调的 `step` 会被抑制，避免两个声音叠加；只有在没有对应命令时才会播 `step`
- `continue` 只在调试会话进行中播放（非调试状态按 F5 播 `start`）
- `restart` 触发后的 1.5 秒内会抑制随之而来的 `stop` / `start`，避免叠音
- 同一事件 120ms 内重复触发只播一次
- 试听与静音互不影响：面板里静音某个事件后，仍可点击试听该事件的语音
- 试听始终使用「中断」语义：点击新的试听会停掉旧的试听及正在播放的事件语音
- 事件语音按当前播放策略处理：默认直接叠加，队列排队等待，中断立即替换当前音频

## 项目结构

```
vancat.vs.messagesound/
├─ Resource/语音包_童真大肥鱼/     内置语音包源文件（构建时嵌入程序集）
├─ src/Vancat.MessageSound/
│  ├─ MessageSoundPackage.cs        AsyncPackage：加载服务、注册菜单
│  ├─ MessageSound.vsct             Tools 子菜单 / 视图 > 其他窗口
│  ├─ source.extension.vsixmanifest
│  ├─ Services/
│  │  ├─ EventCatalog.cs            事件目录（键、标题、图标、快捷键、强调色）
│  │  ├─ VoicePack.cs               语音包 / 音频片段模型
│  │  ├─ VoicePackLoader.cs         清单 / 精简格式解析、头像解析、台词提取
│  │  ├─ VoicePackLibrary.cs        内置 / 用户 / 外部引用的发现与管理
│  │  ├─ BuiltInPackExtractor.cs    把嵌入的内置语音包释放到本地目录
│  │  ├─ SettingsStore.cs           settings.json 读写
│  │  ├─ SoundEngine.cs             NAudio 混音引擎（叠加 / 队列 / 中断、解码缓存、播放进度）
│  │  ├─ MessageSoundService.cs     播放规则、去重、状态事件
│  │  └─ VsEventWatcher.cs          调试 / 构建 / DTE 命令事件监听
│  ├─ ToolWindows/VoicePanelToolWindow.cs
│  ├─ Views/                        WPF 管理面板、主题配色、头像辅助、ViewModel
│  └─ Resources/Icon.png            扩展图标
├─ 构建扩展.bat
└─ Vancat.MessageSound.sln
```

## 构建

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe" `
  "A:\IDE_VC\vancat.vs.messagesound\src\Vancat.MessageSound\Vancat.MessageSound.csproj" `
  /restore /t:Rebuild /p:Configuration=Debug /v:m /nologo
```

- 需要用 Visual Studio 自带的 MSBuild（`dotnet build` 无法生成 VSIX）
- 产物：`src\Vancat.MessageSound\bin\Debug\net472\Vancat.MessageSound.vsix`
- 内置语音包以嵌入资源打包（避免 VSIX 中非 ASCII 文件名在 OPC 打包时被转义），首次运行由 `BuiltInPackExtractor` 释放到本地目录

## 许可协议

本项目采用 **Apache License 2.0** 开源，详见 [LICENSE](./LICENSE) 与 [NOTICE](./NOTICE)。

- 作者：vancat · <https://github.com/haseeex>
- 二次分发（包括修改后分发、VSIX / 二进制分发）必须保留 `LICENSE` 与 `NOTICE` 文件，不得移除 `NOTICE` 中的作者与 GitHub 信息
- 修改过的文件需在文件中注明已修改（Apache-2.0 第 4 条要求）
- 使用源码或衍生作品时请保留本项目的署名与仓库链接