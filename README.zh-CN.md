# Upscaler Manager

基于 [PCVGS-CA/Upshift](https://github.com/PCVGS-CA/Upshift) v1.8.1 的独立定制版，维护分支 `feature/windows-zh-game-fixes`，版本 `1.8.2-local.4`。上游作者为 PCVGS，本项目保留 MIT 署名；不是上游官方发行。

## 安装

从[本仓库发行页面](https://github.com/BelialAtrocious/UpscalerManager/releases/tag/v1.8.2-local.4)下载安装包或便携版；源码、定制补丁和 SHA-256 校验文件在同一页面。安装包当前未签名。

运行 `UpscalerManager-Setup-x64.exe`，按当前用户安装到 `%LocalAppData%\UpscalerManager.App`，开始菜单与桌面显示 **Upscaler Manager**。使用独立蓝紫色图标、包 ID、卸载入口和 `%LocalAppData%\UpscalerManager` 数据目录。不会自动迁移原版残留数据。

也可解压 `UpscalerManager-Portable-x64.zip`，运行 `Upscaler Manager.exe` 启动器。程序为自包含 x64 构建，无需另装 .NET。应用自身没有在线更新源，请手动安装新定制版；组件更新沿用上游功能。

给维护者和新 agent 的完整说明：[定制与上游升级手册](docs/CUSTOMIZATION-GUIDE.zh-CN.md)，入口是根目录 `AGENTS.md`。

## 变更

- 跟随 Windows 浅色／深色模式，在系统切换外观时更新界面与标题栏。
- 记忆上次窗口大小、位置和最大化状态。显示器断开后将窗口移回可用工作区。
- 修正《巫师 3》DX11／DX12 主程序选择和 API 识别；RDR2 显示支持的 DX12／Vulkan，2077 显示 DX12。其他游戏补充动态加载 API 的检测。
- Steam 游戏优先按 App ID 获取封面；2077 本体使用 `1091500`，旧自动匹配缓存重新查询一次，保留手动封面。
- 参考 v1.6 恢复每个游戏的 FSR 4 模型选择：Auto、FP8、INT8、INT8 RDNA 2、INT8 Lite。删除设置页面的全局默认模型。
- 简体中文界面。默认跟随 Windows，也可在“设置 → 常规 → 语言”选择 English 或简体中文，重启后生效。项目名称、文件名、游戏名与外部项目提供的内容保留原文。

## FSR 4 模型

标准模型选择需要游戏安装的 OptiScaler.ini 包含 `Fsr4Model`。OptiScaler 0.9.4 不提供该设置，需使用支持它的测试版。选项与 v1.6 一致，具体可运行性仍取决于显卡、驱动和后端：FP8 需要 RDNA 4；INT8 RDNA 2 与 INT8 Lite 按 OptiScaler 文档要求使用 AMD Vulkan 驱动 FSR 后端。

社区模型来自 [zgauthier2000/fsr4-shader-performance-overrides](https://github.com/zgauthier2000/fsr4-shader-performance-overrides)，在设置的“自备文件”或游戏的“超分辨率”页面导入：

1. 打开作者的 `dll-2026-11-22` 发行页面，根据显卡下载原始 `.7z` 或 `.zip`。
2. 点击“导入 Cyboman 压缩包”。程序验证发行包 SHA-256，并只导入四种模型 DLL。
3. 导入完成后会列出四个模型；已导入过的包不用再导入。到该游戏的“超分辨率”页面，选择 `exact` 或 `lossy`，点击“将社区模型应用到此游戏”；Lite 两个变体仍可用。
4. 支持的新版 OptiScaler 使用独立 `custom/Cyboman/ffx` 后端，保留自带 FSR DLL，上方超分器显示 `Cyboman`，无需安装旧版 OptiScaler。页面显示实际独立路径。
5. 重启游戏，在 OptiScaler 浮层中检查 FSR 版本是否包含 `-cyboman`，例如 `4.1.2-exact-r2-cyboman`。标准 FP8／INT8 模型菜单与社区 DLL 变体独立。RDR2 必须使用 DX12。
6. 选择“关闭（恢复此前的超分设置）”，点击关闭按钮，即可移除独立后端并还原此前设置。改选其他超分器或 HelixSR 也会移除独立后端；卸载沿用文件清单。

社区模型仍要求 DX12。RX 9000、RDNA 1、Vega、Polaris 及含反作弊的游戏不提供安装。存在其他 FSR 文件替换时，请先将其关闭。不会下载或打包任何修改版 AMD DLL，仓库和程序包仅含支持代码。

独立加载按实际代理 DLL 的能力检测；本机 `nightly-20261204`（`9e0e8b71`）已核实支持，夹具保留自带 `4.1.2.4555` 进行了文件事务验证。没有检测到该能力的旧构建仍只允许作者要求的 `4.1.1.2740` 原位替换，绝不直接放宽旧检查。根目录里的旧 DLL 不能掩盖安装记录管理的子目录副本。

参考 AMDNR 的 Off／Exact／Lossy 使用方式，以官方 OptiScaler 自定义 FFX provider API 独立实现；没有复制 AMDNR Launcher 代码。源码证据、配置契约及未测试边界见 [独立后端说明](docs/CYBOMAN-PROVIDER.zh-CN.md)。目前只验证文件、哈希、设置和界面，没有运行真实游戏确认画面、性能或画质。

RDR2 的 API 列表表示游戏支持的接口，不是正在运行的进程所选的接口。

## 构建与验证

使用 .NET 8 SDK 和 Windows App SDK 1.8，保持上游依赖版本：

```powershell
dotnet build Upshift.sln -p:Platform=x64
dotnet run --project tests/Upshift.Regression
powershell -NoProfile -ExecutionPolicy Bypass -File build/Build-Local.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File build/Export-Customizations.ps1
```

回归验证只在仓库内 `.scratch` 创建临时游戏和数据，不改动真实游戏。运行验证前请从仓库根目录执行命令。

窗口状态存入 `%LocalAppData%\UpscalerManager\settings.json` 的 `Window` 字段，语言保存在 `Language`。社区模型存于 `user-files\community-fsr4`。游戏内替换继续兼容原有 `.upshift\manifest.json` 和备份目录记录。

本分支通过 `BelialAtrocious/UpscalerManager` 独立仓库手动交付，自动发布与应用自更新保持关闭；许可与上游的 MIT LICENSE 保持一致。社区项目的脚本采用 GPL-2.0-or-later，社区二进制由用户从作者页面获取。
