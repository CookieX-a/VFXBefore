# VFXBefore 开发文档

## 结构

| 目录 | 内容 | 状态 |
| --- | --- | --- |
| `src/VFXBefore.Core` | 谱面改写、清单、轨迹编码、时间与同步、设置校验、FFmpeg 参数 | 已实现 |
| `tests/VFXBefore.Core.Tests` | 核心库测试 | 已实现 |
| `src/VFXBefore` | 游戏内代码：UMM 入口、Harmony 补丁、界面、渲染、播放 | 待实现 |

核心库不引用 Unity 和游戏程序集，可以脱离游戏测试。涉及游戏对象的代码一律放在 `src/VFXBefore`。

## 构建与测试

需要 .NET SDK 10。核心库同时编译 `net48`（游戏内使用）和 `net10.0`（测试使用），不依赖任何 NuGet 包。

```bash
dotnet run --project tests/VFXBefore.Core.Tests
dotnet build src/VFXBefore.Core -c Release
```

在 Linux 上编译 `net48` 需要 Mono 的参考库（Ubuntu：`apt install mono-devel`），`Directory.Build.props` 会自动使用它。测试里的编码用例需要 `ffmpeg`，找不到时跳过。

游戏内代码编译时需要游戏自带的程序集和 Unity Mod Manager。这些文件不能提交到仓库。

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
2. 设置 `Time.captureFramerate`，接管 `scrConductor.songposition_minusi`，开启自动游玩。
3. 按 0 偏移逐帧把游戏摄像机画进 RenderTexture，界面不在其中。
4. 异步读回像素，通过管道交给 FFmpeg（`Ffmpeg.EncodeArguments`），写到 `.part`。
5. 成功后改名，生成衍生谱面（`ChartRewriter.Rewrite`），更新 yaml。
6. 还原玩家的设置。取消或失败时删除 `.part`。

占用上限是近似实现：限制编码线程（`UsageBudget.EncoderThreads`），并在帧间暂停（`UsageBudget.PauseMs`）。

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

VFX 和 VFXPro 使用 `level.vfx.adofai`、`back.vfx.mp4`、`vfx.yaml`。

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
    camera:                    # 仅 GlobalVFX
      encoding: "gzip-base64"
      data: "..."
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

随后逐帧排列。镜头每项为 `x, y, rotation, size`（4 个 f32）。星球每项为 `x, y, scale`（3 个 f32）、`r, g, b, a, visible`（5 个 u8）。

## 待在游戏里验证

下面几项来自公开资料和第三方项目，还没有在游戏里确认。实现游戏层时逐项核对：

- `settings.vidOffset` 的单位和正负方向。
- 装饰判定框的字段名（当前识别 `hitbox` 和 `failHitbox`）。
- 不同版本谱面中 `loopVideo` 的取值。
- `scrConductor`、`scrVfxPlus` 等类在目标版本中的成员。
- 哪些特效按真实时间运行，需要在导出时接管。

## 贡献约定

- 不提交游戏文件、第三方二进制和 FFmpeg。
- 本项目是 MIT 协议，不要复制 GPL 项目的代码。
- 改动核心库要带测试。
