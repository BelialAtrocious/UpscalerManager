# Upscaler Manager：独立定制与上游升级手册

这份文档面向没有聊天历史的新 agent。目标是在 PCVGS-CA/Upshift 大版本更新后，快速建立新分支并保留本地定制，同时交付可安装的 Upscaler Manager。先阅读根目录 `AGENTS.md`；`CLAUDE.md` 是上游历史，里面过去的发布许可、测试机器和游戏状态不能当作本次授权。

## 1. 当前事实与交付约定

| 项目 | 当前值 |
| --- | --- |
| 上游 | `https://github.com/PCVGS-CA/Upshift` |
| 基线 | `v1.8.1`，提交 `396721a154326c8dc2beadaaa1920bc44fa3eefb` |
| 本地分支 | `feature/windows-zh-game-fixes` |
| 本地版本 | `1.8.2-local.4`，统一在 `Directory.Build.props` 设置 |
| 产品／安装显示名称 | `Upscaler Manager` |
| Velopack 包 ID／卸载注册表子键 | `UpscalerManager.App` |
| 安装根目录 | `%LocalAppData%\UpscalerManager.App`，程序在 `current\` |
| 主程序／程序集 | `UpscalerManager.exe`／`UpscalerManager.dll` |
| 数据目录 | `%LocalAppData%\UpscalerManager` |
| 快捷方式 | `Upscaler Manager.lnk`，独立 AUMID |
| 官方更新 | 本应用自更新禁用；组件下载、目录与驱动检查沿用上游逻辑 |
| 远端交付 | 用户于 2026-12-04 授权首次手动上传至 `BelialAtrocious/UpscalerManager`；`origin` 指向独立仓库，`upstream` 保留上游；不自动发布未来版本 |

机器可读摘要在 `customization-baseline.json`。升级成功后更新其基线、版本和分支；导出脚本使用这里的 `upstreamRef`，不能遗漏。

先检查当前提交与工作树，不能仅凭 `git log` 判断定制是否存在。提交使用已核实 GitHub 账号的身份及 GitHub noreply 邮箱；不要使用上游 PCVGS 身份提交。已有源码 ZIP、二进制 Git 补丁及基线记录可用于恢复，不依赖创建提交。

程序第一次运行创建独立数据目录，不自动迁移、覆盖或删除 `%LocalAppData%\Upshift` 或旧 `%LocalAppData%\PCVGS\UpscalerManager`。用户卸载了原版，也不代表残留数据可以删除。需要迁移时另行设计和获得该操作授权。

保留 `Upshift.sln`、项目目录、C# 命名空间、`UPSHIFT_TEST_DATA` 和游戏内 `.upshift` 格式，减少升级冲突。这些是内部兼容标识，不能全项目搜索替换为新产品名。

## 2. 先保存，再动分支

从仓库根目录执行。若系统没有 Git，本机有 `.tools\git\cmd\git.exe`；若没有 dotnet，本机有 `.tools\dotnet\dotnet.exe`。`.tools` 及 `.scratch` 不在源码 ZIP 中，新机器自行安装 .NET 8 SDK 与 Git 即可。

```powershell
git status --short --branch
git remote -v
powershell -NoProfile -ExecutionPolicy Bypass -File build/Export-Customizations.ps1
```

导出默认位于 `releases\<version>\source`：

- `UpscalerManager-source.zip`：包含新建源文件的完整工作树快照。
- `UpscalerManager-customizations.patch`：从指定上游基线到当前代码的全部差异，含二进制图标。
- `snapshot.json`：基线、HEAD、源码 tree、分支、版本与导出时间。
- `SHA256SUMS.txt`：交付文件校验值。

脚本使用 `.scratch` 内的独立 Git index，不改变正常暂存区、不创建提交、不写作者身份。它在基线 index 上验证补丁可以应用。已有同目录同名导出会被更新；要保留每次快照，用 `-OutDir releases\snapshots\<unique-name>`。

若仓库丢失，重新克隆上游、获取对应基线后，可先在基线上应用补丁：

```powershell
git switch -c restore/upscaler-manager v1.8.1
git apply --check <snapshot-folder>/UpscalerManager-customizations.patch
git apply <snapshot-folder>/UpscalerManager-customizations.patch
```

## 3. 将定制移植到新的上游版本

建议在独立 worktree 上做，原工作树和旧安装包保留作为参考。先确认用户要求的是本地迁移还是远端发布，本地迁移不需要推送。

```powershell
git fetch upstream --tags
git log --oneline v1.8.1..<new-upstream-tag>
git diff --stat v1.8.1..<new-upstream-tag>
git worktree add -b custom/<new-version> .scratch/worktrees/<new-version> <new-upstream-tag>
git -C .scratch/worktrees/<new-version> apply --3way --index <absolute-path-to-exported-patch>
```

将占位符替换成具体标签和路径，不能原样执行。worktree 放在原项目已忽略的 `.scratch` 内，避免覆盖当前未提交的用户工作。若远端 `origin` 已被用户修改，先确认 fetch 的仓库来源；不要把它强制改回上游。

补丁冲突很正常。以新上游的结构与行为为基础，按下面的功能契约逐项恢复。上游已经修好的功能无需重复加旧实现。遇到安装器、备份、manifest、OptiScaler v10 布局变化时，先读新流程，禁止把旧文件整体覆盖过去。

如果定制日后已经按功能提交，也可在新分支 cherry-pick 那些提交；仍要按契约验证，不能把“无冲突”当作测试通过。`git apply --3way` 需要旧基线 Git 对象；若对象不全，获取旧标签后重试，或按功能人工移植。

迁移结束后：

1. 更新 `customization-baseline.json` 的 `upstreamRef`、`upstreamCommit`、分支、版本。
2. `Directory.Build.props` 用新的 `<upstream-next>-local.N` 版本，`CHANGELOG.md` 加对应完整标题。升级上游基线与本地版本是两个字段。
3. 确认新上游没有重新打开自更新、共享数据目录或上游 GitHub 发布任务。
4. 跑回归、隔离 UI、Release 和安装包检查，记录剩余未测项。
5. 导出新的源码与补丁；只有用户明确要求才提交到远端或发布。

## 4. 功能地图与不可丢失的契约

| 定制 | 主要入口 | 升级后的验收条件 |
| --- | --- | --- |
| 独立品牌 | Core `Services/AppIdentity.cs`，App csproj／manifest，`build/package.ps1` | 包 ID、EXE、数据、快捷方式、图标和卸载入口均独立；保留上游 MIT 署名 |
| 系统主题 | App `Helpers/Theme.cs`、`App.xaml`、`Helpers/Ui.cs`、`MainWindow.xaml` | 启动及运行时跟随 Windows；共享卡片、chip、文字与标题栏颜色更新 |
| 窗口状态 | App `Helpers/WindowState.cs`，Core `Services/AppSettings.cs` | 保存普通位置／尺寸、最大化状态；最小化不污染普通尺寸；掉线显示器窗口回到工作区 |
| API 识别 | Core `Detection/GraphicsApiDetector.cs`、`GameAnalyzer.cs` | 巫师 3 DX12 优先、显式 DX11 优先于自动选择；RDR2 是 DX12\|Vulkan 支持列表；2077 DX12 |
| 封面 | Core `Artwork/ArtworkFinder.cs`、`HeroArt.cs`、`Services/GameLibraryService.cs`、`Util/NameMatch.cs` | Steam App ID 优于名称；2077 本体 `1091500`；Ultimate／中文可匹配，DLC 不混淆；保留自选和 Steam 本地封面 |
| 标准 FSR4 | Core `Install/Fsr4Models.cs`、`OptiScalerOptions.cs`，App `OptiScalerOptionsView.cs` | Auto／FP8／INT8／INT8 RDNA2／INT8 Lite 五项；每游戏单独保存；无全局默认；Auto 写 `auto` |
| 社区 FSR4 | Core `UserFiles/CommunityFsr4.cs`、`OptiScalerInstaller.cs`、`OptiScalerUpdates.cs`，App `Views/CommunityFsr4View.cs`、`InstallRunner.cs` | 固定哈希导入四变体；新版独立 provider 与启用前设置快照；旧 override 兼容检查和还原；升级／撤销／修复／互斥 |
| 中文 | Core `Localization/L.cs`、`zh-CN.json`，App `Localization.cs`、`Helpers/Translate.cs`、XAML／代码 UI | Windows 跟随／English／简中；重启应用语言；XAML 键可解析；文件名、ini 值、游戏名不参与翻译 |
| 小窗口设置布局 | App `Helpers/SettingsRows.cs`、`Views/SettingsPage.xaml[.cs]` | 搜索框不拉高，长说明换行，控件可转下方，分类可横向滚动 |
| 测试隔离 | App `App.xaml.cs`、`MainWindow.xaml.cs`、`Services/CrashLog.cs` | Debug 的 `UPSHIFT_TEST_DATA` 在数据迁移前生效；日志也隔离；Release 忽略测试变量 |

### FSR 的两套选项不能混淆

标准 `Fsr4Model` 是 OptiScaler 的 ini 选项：`auto`、`0` FP8、`1` INT8、`2` INT8 RDNA2、`3` INT8 Lite。仅在已安装 ini 有该键时写入。0.9.4 没有；需要支持它的测试版。FP8 和 Vulkan 驱动 FSR 后端的限制要保留提示，不能暗示所有显卡／API 都能运行所有选项。

社区四变体仍为 `exact`、`lossy`、`4.1.2l-exact`、`4.1.2l-lossy`，只接受作者 `dll-2026-11-22` 的固定 `.7z`／`.zip`。local.4 优先使用新版 OptiScaler 的 `custom/Cyboman/ffx` 独立后端，按真实 `OptiDllPath` 解析目标；代理 DLL 仅作为数据读取以检测加载能力。保留新 OptiScaler 及自带 FSR DLL，不再要求其自带 DLL 是 4.1.1。未检测到自定义加载能力时，旧的原位替换仍严格要求原 DLL `4.1.1.2740`。不能简单取消旧版本检查。两种模式均限 DX12，保留 GPU 代际、反作弊、冲突和目录边界检查。详细来源和契约见 `docs/CYBOMAN-PROVIDER.zh-CN.md`。

local.3 的旧替换回归仍保留。local.4 可同时传入已有官方 OptiScaler 缓存和用户 RX6000 `.7z`，在 `.scratch` 复制新版代理、自带 `4.1.2.4555` 和四个真实模型进行文件事务验证；未加载／执行游戏代理或模型 DLL。普通回归使用明确的模拟 loader 和元数据；两者均不能当作真实渲染、画质和性能验证。

导入与应用仍分开：已导入库存可直接沿用，选模型后点击 Apply；先显示成功对话框再重建页面。新版将 `Dx12Upscaler=Cyboman` 与 `[Cyboman] UpscalerIndex=0` 一起写入，不改全局 SDK 的版本索引。manifest 可选 `CommunityFsr4` 记录模型、哈希和启用前设置，独立文件由 `Added` 追踪；旧 `Overrides` 能迁移和还原。关闭时移除后端并还原快照；普通超分器和 HelixSR 切换也要清掉 provider。浮层的超分器可显示 Cyboman，检查 `*-cyboman` 版本，不把它作为标准模型菜单新条目。

应用时标准 `Fsr4Model` 置 Auto、启用支持的 INT8 开关，仅在已有键时设 `Fsr4DoNotLoadAmdxc64=true`；独立模式将 FFX 库路径设 auto 以退出旧 HelixSR 重定向。关闭只还原仍与本程序写入值一致的键，保留外部后改设置。唯一新增的 provider ini 键是 `[Cyboman] UpscalerIndex`；原有普通键仍依照构建形状映射。更新／撤销／修复要保留自定义索引和文件所有权；新构建无 loader 或改变 provider 根目录时拒绝或回滚，提示先关闭后重新应用。不要把 Windows ProductVersion 当成模型运行时版本。

### 中文与品牌的维护方法

`L.T` 对英文原句精确查词，`L.F` 处理插值格式。XAML `{loc:Translate Key=s...}` 的键来自英文原句 UTF-8 的 SHA-256 前 12 个大写十六进制字符，前加 `s`。资源键保留 Upshift 原句，显示层再换为 Upscaler Manager；明确的 PCVGS／上游归属文本保持原名。

新增或修改上游文案后同时更新资源与 XAML ID；不要只修改译文键而不改 XAML。英文回退也要测试。JSON 中大小写不同的键是允许的，Windows PowerShell 5 的 `ConvertFrom-Json` 对这些键会报错；应用使用 System.Text.Json，此现象不是资源损坏。

不要把 `TextBlock`、控件对象或动态 `Content` 强制包成 `L.T(...)`。旧 `.scratch/Localize` 是一次性批处理工具，曾误包控件且不在交付源码内，不要依赖或重跑。新 UI 按已有局部模式手工接入。

## 5. 构建、图标与安装包

环境：Windows x64、.NET 8 SDK。Windows App SDK 保持 1.8 的组件引用版本，避免换成 metapackage 或 2.x；`EnableMsixTooling=true` 与 `WindowsAppSDKSelfContained=true` 都要保留。

一条命令完成 Debug、fixture 回归、Release 自包含发布和 Velopack 安装包：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build/Build-Local.ps1
```

默认产物在 `releases\<version>`：`UpscalerManager-Setup-x64.exe`、`UpscalerManager-Portable-x64.zip`、`UpscalerManager.App-<version>-full.nupkg`、`releases.win.json`、`release-notes.md` 和 `SHA256SUMS.txt`。Setup 按用户安装，主窗口不提权；游戏的受保护目录仍使用原来的单操作 UAC helper。

脚本自动优先使用项目内 `.tools` SDK／NuGet 缓存，否则使用 PATH 的 dotnet。Velopack 由根目录 `dotnet-tools.json` 固定在 1.2.158。主程序改名后要保证 helper、卸载临时副本、快捷方式和 vpk `--mainExe` 都一致。

`build/package.ps1` 也可单独调用，`PublishDir` 必须选空目录；脚本不清空已有发布目录，以免混入旧版或误删文件。验证解压副本保留在输出下 `.package-check-*`，方便复查。

Velopack 不允许向已有同版本或更高版本的发行目录再次打包。重复构建时用 `Build-Local.ps1 -OutDir releases\<unique-name>` 指定新目录，或在正式迭代时增加 `local.N` 并同步版本记录；不要为此删除旧交付文件。

图标：`Assets/UpscalerManager.svg` 为矢量源，`build/New-BrandAssets.ps1` 用 System.Drawing 生成一致的 PNG 与含 7 个尺寸的 ICO。修改形状时同时调整 SVG 和生成脚本，然后执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build/New-BrandAssets.ps1
```

打包检查 EXE、Setup、便携 launcher 的嵌入图标以及更新包中的图标。XAML 编译资源可能嵌在 `UpscalerManager.pri`，不能仅以是否有独立 `.xbf` 文件判断完整性。

安装包当前未签名。若操作系统阻止运行，检查 CodeIntegrity/Operational 的 3077 和独立数据目录的 `logs/crash.log`；不要修改或绕过系统安全策略。本项目没有自己的在线更新源，不能把原作者 release URL 当成这个包的更新源。

## 6. 验证矩阵与完成标准

自动回归：

```powershell
dotnet run --project tests/Upshift.Regression
git diff --check
```

回归程序要求从仓库根目录执行；只改 `.scratch/regression-<guid>`，保留 fixture 供 UI 检查。测试项目的 `FileVersion=4.1.1.2740` 是社区兼容版本 fixture，不能顺手改为产品版本。

普通回归包含模拟独立 loader；真实原始包用 `--community-archive <已有包>`，已有官方缓存用 `--optiscaler-source <已解压目录>`。均不下载、不执行 DLL，目标仅 `.scratch`。真实包还导入 `.scratch/ui-data` 供 UI 验证。其他 GPU 包未测，不能声称全部发行包已实测。具体通过数量见 `LOCAL-VALIDATION.md`。

隔离 UI 可用 `build/Test-LocalUi.ps1`。先构建 Debug 并跑回归，再执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Start
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Settings
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Snapshot
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Light
# 下一次截图前让界面处理主题请求；无需更改系统设置。
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Snapshot
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Dark
powershell -NoProfile -ExecutionPolicy Bypass -File build/Test-LocalUi.ps1 Stop
```

脚本仅指向 Debug EXE，测试数据是 `.scratch/ui-data`；输出 `.scratch/ui-snapshot.png`。也支持 About、Updates、Tree、Move、Bounds、Maximize、Restore。先 Move → 正常 Stop → Start → Bounds，验证窗口位置；再 Maximize → Stop → Start → Bounds → Restore，验证最大化恢复。

`Start -FixtureDir .scratch\regression-<guid>\<game-folder>` 可指定已有安装记录的仓库内夹具，拒绝项目 `.scratch` 外的路径。默认 `second-game` 带有仅用于检测、从不启动的 DX12 EXE，使用真实的稳定路径 ID；不要随意改成 `ui-fixture`，否则应用后的重新扫描会换 ID，造成过期界面。

社区 UI 验收：临时游戏导入已有包，确认成功对话框和持久四模型库存；用新回归中的 `provider-game` 打开 Exact → Apply，核对独立文件／`CommunityFsr4`／哈希、自带 DLL 保持原值、上方超分器 Cyboman；关闭 → 应用，核对文件删除及启用前设置还原。旧式 `nested-game` 用于无 loader 时的严格版本检查。UI Automation ID 为 `CommunityFsr4ModelBox`、`CommunityFsr4ApplyButton`、`CommunityFsr4Inventory`。FileVersionInfo 仅读元数据，不加载 DLL。

完成时至少记录：

- 构建无 warnings／errors；回归全部通过；补丁可应用到记录的基线。
- 标题、About、EXE 元数据、包 nuspec、快捷方式标识和新图标一致。
- AppUpdates 的手动检查不会联系上游应用 release，更不会下载覆盖；组件更新功能仍可用。
- 中文／英文启动、主题切换、窄窗口、窗口普通与最大化恢复。
- 五项标准模型逐游戏保存；社区导入入口、拒绝未知包、切换／还原／卸载记录。
- Setup、便携包和源码快照的 SHA-256；包中没有下载的修改版 AMD／NVIDIA DLL。

如只做了 Debug UI 和安装包结构验证，就明确写“未运行真实安装器／真实游戏”。不要把旧 `CLAUDE.md` 的历史测试计入本次结果。真实游戏测试、UAC、显示器拔插、社区原始包、画质和性能需单独记录。

## 7. 给下一位 agent 的启动提示词

> 这是 Upscaler Manager 独立定制分支，交付仓库为 BelialAtrocious/UpscalerManager。请先读 AGENTS.md、customization-baseline.json、docs/CUSTOMIZATION-GUIDE.zh-CN.md 和 LOCAL-VALIDATION.md，并检查 Git 未提交修改。先导出快照，再以指定上游新标签创建独立 worktree，按功能地图恢复定制。保留独立包 ID／数据／图标、禁用上游应用自更新、保留中文、主题、窗口、API／封面、逐游戏 FSR4 与用户导入社区模型。使用临时 fixture 验证并生成本地安装器和新的源码补丁。仅当用户明确要求本次远端交付时才推送或发布，不要动真实游戏，不要把上游历史环境当成本机现状。
