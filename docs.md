# VFXBefore 开发文档

## 结构

| 目录 | 内容 | 状态 |
| --- | --- | --- |
| `src/VFXBefore.Core` | 谱面改写、清单、轨迹编码、时间与同步、设置校验、快捷键匹配、FFmpeg 参数 | 已实现 |
| `tests/VFXBefore.Core.Tests` | 核心库测试 | 已实现 |
| `src/VFXBefore` | 游戏内代码：UMM 入口、Harmony 补丁、界面、渲染、播放 | 已实现，待实机验证 |

核心库不引用 Unity 和游戏程序集，可以脱离游戏测试。涉及游戏对象的代码一律放在 `src/VFXBefore`。

## 构建与测试

需要 .NET SDK 10。核心库同时编译 `net48`（游戏内使用）和 `net10.0`（测试使用），不依赖任何 NuGet 包。

```bash
dotnet run --project tests/VFXBefore.Core.Tests
dotnet build src/VFXBefore.Core -c Release
```

在 Linux 上编译 `net48` 需要 Mono 的参考库（Ubuntu：`apt install mono-devel`），`Directory.Build.props` 会自动使用它。测试里的编码用例需要 `ffmpeg`，找不到时跳过。

### 编译模组

游戏内代码对照 2.9.7 编写，编译时引用游戏的 `Managed` 目录（含 `UnityModManager` 子目录）。用环境变量 `GameManagedDir` 或仓库根目录下的 `Local.props`（不提交）指定：

```xml
<Project>
  <PropertyGroup>
    <GameManagedDir>游戏目录/A Dance of Fire and Ice_Data/Managed</GameManagedDir>
  </PropertyGroup>
</Project>
```

```bash
dotnet build src/VFXBefore -c Release
```

打发布包（需要 Python 3 和 gyan.dev 的 `ffmpeg.exe`），结果在 `dist/`：

```bash
python tools/pack.py path/to/ffmpeg.exe
```

核心库源码直接编进 `VFXBefore.dll`。FFmpeg 二进制只进发布包，不提交到仓库；它是 GPL v3，发布时要保留包内的许可证和源码链接。

游戏文件不能提交到仓库。

### 没有游戏文件时

`stubs/` 是按模组用到的部分手写的接口声明（没有实现，不含游戏代码），构建机器用它代替游戏程序集：

```bash
dotnet build src/VFXBefore -c Release -p:UseStubs=true
```

用到新的游戏接口时要在 `stubs/` 里补声明。本机有游戏的话请另外不带 `UseStubs` 编一次，确认签名和游戏一致。

## 发布

`main` 是可发布的源码，`dev` 用于开发中的改动，通过 PR 合入 `main`。

推送到 `main` 的提交标题里带 `[tag]` 时，GitHub Actions（`.github/workflows/release.yml`）会测试、构建、打包，然后创建同名的 tag 和 Release。标题里有多对方括号时取最后一对。

1. 写 `releases/<tag>.md`，它是 Release 的说明，也是更新日志，旧文件保留。
2. 合入 `main`，让最后一个提交的标题带 `[<tag>]`，例如 `修复偏移 [v0.1.2]`。用 GitHub 的合并按钮时，默认标题里没有方括号，需要在确认合并前改标题。

tag 是 `v1.2.3` 这类版本号时，打包前会写进 `Info.json`。缺少说明文件、tag 已存在或任何一步失败时，不会发布任何东西。一次推送多个提交时只看最后一个提交的标题。

其他分支不会自动发布。需要时在 Actions 页面手动运行 `release`，`ref` 参数填分支名（默认 `main`）。

## 游戏内代码

| 文件 | 职责 |
| --- | --- |
| `Main.cs` | UMM 入口、设置、启用与停用 |
| `Compat.cs` | 逐个打补丁、接口自检、跨 Unity 版本的差异 |
| `Host.cs` | 谱面跟踪、播放同步、IMGUI 界面 |
| `HotkeyInput.cs` | 跟踪按住的键，触发和录制快捷键 |
| `Session.cs` | 识别衍生谱面，读取清单 |
| `RenderJob.cs` | 逐帧渲染（导出与 `back-mine` 合成共用）、视频定位、摄像机重定向 |
| `Visuals.cs` | 决定隐藏哪些内容 |
| `Patches.cs` | Harmony 补丁 |
| `Encoder.cs` | 查找并驱动 FFmpeg |

### 版本兼容

`Info.json` 不限定游戏版本。启动时 `Compat` 解析程序集引用的每个外部成员，并逐个应用补丁类；缺失项写进日志，只有歌曲时间补丁失败时停用导出。新增代码时避免使用只有新版 Unity 才有的接口，需要的话像 `Compat.RefreshRate` 那样按反射取。

隐藏物体用 `Renderer.forceRenderingOff`：游戏自己切换 `enabled` 时不会让它重新出现，判定照常运行。

## 设计

### 模式与烘焙规则

“哪些内容进视频”只有一个判断入口：`ChartRewriter.IsBaked`。导出渲染和谱面改写都必须调用它，两边不一致会导致装饰缺失或重复。

| 内容 | VFX | VFXPro | GlobalVFX |
| --- | --- | --- | --- |
| 图片装饰 `AddDecoration` | 烘焙 | `depth >= 0` 烘焙 | 烘焙 |
| 带判定框的装饰 | 保留实时 | 保留实时 | 画面进视频，判定保留 |
| `CustomBackground`、背景 `Flash` | 烘焙并从谱面删除 | 同左 | 进视频，谱面不删 |
| 文字、物体、粒子、轨道、滤镜 | 实时 | 实时 | 烘焙 |

没有写 `depth` 的装饰按前景处理。

GlobalVFX 的衍生谱面只改 `bgVideo`、`vidOffset`、`loopVideo`。装了模组时在载入阶段跳过视觉内容；删掉 yaml 后谱面仍能打开。

### 导出流程

1. `ExportPlan.Create` 校验设置、检查重名，拒绝对衍生谱面二次导出。
2. 开启自动游玩并从头播放。设置 `Time.captureDeltaTime = 1 / (fps × pitch)`，接管 `scrConductor.songposition_minusi`。
3. 把游戏摄像机画进 RenderTexture，叠加层界面不在其中。有背景视频时先定位到本帧，解码没完成就把 `timeScale` 置 0 等待。
4. 读回像素，通过管道交给 FFmpeg（`Ffmpeg.EncodeArguments`），写到 `.part`。
5. 成功后改名，生成衍生谱面（`ChartRewriter.Rewrite`），更新 yaml。
6. 还原玩家的设置。取消或失败时删除 `.part`。

导出只能在编辑器里进行，且要求谱面已保存。导出时不记录镜头轨迹：播放时的实时镜头由同一套谱面事件驱动。

占用上限是近似实现：限制编码线程（`UsageBudget.EncoderThreads`），并在帧间暂停（`UsageBudget.PauseMs`）。

### 快捷键

设置里存成 `Alt+X` 这样的字符串（`HotkeyChord`），键名与 `KeyCode` 一致，`Alt`、`Control`、`Shift` 表示左右任意一个，录制得到的是具体的一侧。匹配要求按住的键和按下顺序完全一致（`Hotkey.Matches`）。录制期间拦截 `scnEditor.Update`，避免按键同时触发编辑器操作。

默认值对照过 2.9.7 编辑器的按键表：带 X 的组合有 `Ctrl+X`、`Ctrl+Shift+X`、`Ctrl+Alt+X` 和放置砖块用的 `X`（可配 Shift、反引号），修饰键须完全一致才触发。

### 记住上次的选择

`ExportPreferences` 作为 `Settings.Export` 随模组设置存取，在关闭 VFX Now 和开始导出时写入。和默认值相同的分辨率、帧率、格式和文件名存成空值，读取时重新取默认值。占用上限单独存在 `Settings.UsageLimit`。

### 时间轴

视频时间轴就是歌曲时间轴：第 `n` 帧对应歌曲时间 `firstFrameTime + n / fps`。谱面音高不是 100% 时，游戏会按音高改变视频播放速度。

衍生谱面依靠游戏原生的定位方式，即 `songTime - countdownOffset + vidOffset`，所以：

```
vidOffset(ms) = round((countdownOffset - firstFrameTime) * 1000)
```

GlobalVFX 播放时由模组每帧调用 `SyncPolicy.Decide`：

| 偏差 | 处理 |
| --- | --- |
| ≤ 20 ms | 按原速播放 |
| 20–250 ms | 调整播放速度追赶，幅度不超过 8% |
| > 250 ms | 跳转 |

视频尚未准备好（时长未知）时不要调用。

### 星球叠加

`PlanetOverlayPolicy.Decide` 只在打开谱面时调用。导出完成后即使仍在编辑器里也不调用，退出重进后才检测。原因是 `back-mine` 含有本机玩家的星球，对谱面作者和其他人没有用处。

`back-mine` 生成后，把原视频哈希写入 `mineSourceSha256`。作者重新导出后哈希不一致，模组询问是否重做。

## 文件格式

### 文件夹

```
level.adofai             原谱面，不修改
level.gvfx.adofai        衍生谱面
back.gvfx.mp4
gvfx.yaml
back-mine.gvfx.mp4       玩家选择预处理后生成
```

文件名里的 `gvfx` 按模式换成 `vfx`（VFX）或 `vfxp`（VFXPro）。清单内的 `mode` 字段用 `vfx`、`vfxpro`、`gvfx`。

### 清单

```yaml
# 由 VFXBefore 生成
version: 1
entries:
  - mode: "gvfx"               # vfx / vfxpro / gvfx
    chart: "level.adofai"
    derivedChart: "level.gvfx.adofai"
    video: "back.gvfx.mp4"
    videoSha256: "..."
    chartSha256: "..."
    width: 1920
    height: 1080
    fps: 60
    frames: 10800
    firstFrameTime: -1.6       # 第 0 帧的歌曲时间（秒）
    planets:                   # 仅在分离星球时
      encoding: "gzip-base64"
      data: "..."
```

模组只接管 `derivedChart` 里列出的谱面。解析器（`MiniYaml`）只支持块状映射、列表、单行标量和注释。

清单可能来自下载的谱面包，所以按不可信数据处理：

- `chart`、`derivedChart`、`video` 只能是同一文件夹内的文件名。
- `video` 只能是 `.mp4` 或 `.webm`。
- 轨迹只解压头部声明的长度。

### 轨迹二进制

gzip 解压后为小端数据：

| 字段 | 类型 |
| --- | --- |
| 魔数 `VBTK` | 4 字节 |
| 版本（1） | u8 |
| 类型（1 镜头，2 星球） | u8 |
| 帧数 | i32 |
| 每帧项目数 | u8 |

随后逐帧排列。镜头类型目前只有编解码实现，不写入清单；每项为 `x, y, rotation, size`（4 个 f32）。星球每项为 `x, y, scale`（3 个 f32）、`r, g, b, a, visible`（5 个 u8）。

## 待在游戏里验证

成员名和补丁目标已对照 2.9.7 的程序集确认。下面几项只能在运行时确认：

- 导出分辨率或宽高比与屏幕不同时的画面。镜厅等效果先画到游戏自己的纹理，可能仍按屏幕分辨率。
- 是否有界面画布经由游戏摄像机渲染而被录进视频。
- 哪些动画按真实时间运行，逐帧渲染时速度不对。
- `forceRenderingOff` 是否覆盖了所有要隐藏的物体。
- `back-mine` 合成时星球的位置和特效。
- 谱面文件里装饰判定框字段（`hitbox`、`failHitbox`）和 `loopVideo` 的取值。

## 贡献约定

- 不提交游戏文件、第三方二进制和 FFmpeg。
- 本项目是 MIT 协议，不要复制 GPL 项目的代码。
- 改动核心库要带测试。
