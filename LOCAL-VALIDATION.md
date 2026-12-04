# Upscaler Manager 本地验证记录

版本：`1.8.2-local.4`；日期：2026-12-04；基线：上游 `v1.8.1`；分支：`feature/windows-zh-game-fixes`。保留 local.2／local.3 的历史基础验证，本轮独立加载证据单列如下。

## local.4：独立 Cyboman FFX 后端

- 已通过 180 项回归：用户已有 RX6000 原始 `.7z` + 本机已有官方 `nightly-20261204` 解压缓存；所有写入均为 `.scratch/regression-8b574ceba8fd49dca42137a4493dcaf3` 等隔离夹具，不修改原缓存、真实游戏或正常应用数据。
- 真实缓存代理 ProductVersion 为 `10.0.0-dev (9e0e8b71) (20261204_045940)`，自带 FSR 为 `4.1.2.4555`。检测只读文件字节标识和 ini，不加载代理或模型 DLL。普通回归使用明确的模拟 loader，不把其当作实际 OptiScaler。
- 四个真实模型均通过独立 provider 应用、哈希、逐游戏记录和 Verify。每次应用期间对自带 DLL 保持禁止写入／删除的文件锁；新版代理与自带 DLL 的 SHA-256 全程不变。
- 逐游戏 `SettingsBefore` 在四次变体切换中保留；独立 `[Cyboman] UpscalerIndex=0` 不改全局 `[FSR] UpscalerIndex`。关闭还原开启前的 XeSS、标准模型、INT8 开关和驱动偏好，并删除新增版本索引。
- 已覆盖未知现存 provider 文件拒绝、游戏目录外路径拒绝、根目录／嵌套／显式 OptiDllPath、写锁失败回滚、外部修改过的模型不静默删除、缺失模型重应用、缺失 ini 的修复、自定义文件所有权保留。
- 已覆盖旧 local.3 override 迁移，原备份按字节还原；普通升级无旧缓存时保留 provider、自定义索引和 manifest；撤销升级后 Verify 通过。不支持 loader 的目标构建在写入前拒绝。
- 已覆盖普通 Configure 选择 HelixSR 时同一事务移除 Cyboman 并恢复驱动偏好；重新启用 Cyboman 清除 HelixSR 路径重定向，关闭可恢复此前 HelixSR 设置。
- 卸载通过原有文件清单移除独立 provider；保留游戏存档及另一个用户自行安装的 `custom/UserProvider` 文件。
- Debug 编译成功，0 警告、0 错误。隔离简中界面实际点击 Exact → 应用：成功对话框显示 `4.1.2-exact-r2-cyboman`，页面显示独立路径及 stock `4.1.2.4555`，上方超分器为 Cyboman，未创建 legacy override。
- 实际关闭／重启隔离 Debug UI 后，原 Exact 选择仍在。点击关闭 → 应用后，独立文件和 provider 记录移除，启用前 `Dx12Upscaler=xess`、`Fsr4Model=3`、`Fsr4GpuSupport=0`、`Fsr4DoNotLoadAmdxc64=false` 均恢复；stock DLL 哈希不变。
- UI 证据：`.scratch/community-local4-applied.png`、`.scratch/community-local4-restored.png`。测试 Debug 进程已正常关闭，未终止正常安装版。
- AMDNR 仅作 Off／Exact／Lossy 交互参考；没有复制其只读 Launcher 实现。独立接入采用 OptiScaler 官方自定义 provider API，证据和维护契约见 `docs/CYBOMAN-PROVIDER.zh-CN.md`。没有下载新社区二进制，没有执行模型、真实游戏或新安装器，也没有验证画质／性能。

复现完整离线输入回归：

```powershell
dotnet run --project tests/Upshift.Regression -- --community-archive "$env:USERPROFILE\Downloads\fsr4.1.2-cyboman-rx6000-2026-11-22.7z" --optiscaler-source "$env:LOCALAPPDATA\UpscalerManager\components\optiscaler-nightly-nightly-20261204"
```

仅在这些输入已存在时运行；不自动下载。普通回归使用 `dotnet run --project tests/Upshift.Regression`。安装包／源码身份和校验结果见交付目录的 `package-validation.json`、`source/snapshot.json` 与两份 `SHA256SUMS.txt`。

## local.1–local.3 自动回归（历史）

`tests/Upshift.Regression` 共 79 项普通检查；加入用户提供的固定 RX6000 原始包后，共 105 项检查通过，使用项目 `.scratch` 内创建的模拟游戏和隔离数据。

- 《巫师 3》DX11／DX12 可执行文件检测、默认选择 DX12、用户显式选择 DX11。
- RDR2 支持的 DX12／Vulkan、2077 DX12、跨读取边界和 UTF-16 的动态 API 字符串；不把代理模组 DLL 当成游戏 API。
- Steam App ID、2077 Ultimate／中文名称、DLC 排除、旧自动封面迁移和自选封面保留。
- 五种 FSR 4 模型逐游戏写入与读回；修改一个游戏不改变另一个游戏；旧 ini 不凭空增加模型设置。
- 社区模型兼容版本检查、RX 9000 和反作弊阻止、覆盖记录、变体切换、完整性检测、原 DLL 按字节恢复、带覆盖卸载。
- 非固定哈希的社区压缩包拒绝导入。
- 使用安装记录中实际管理的嵌套 DLL 路径进行兼容检查；根目录的兼容旧 DLL 不能掩盖子目录中不兼容的副本。
- 社区模型应用时标准模型恢复 Auto，按 ini 结构映射 INT8，仅在已有键时设置 `Fsr4DoNotLoadAmdxc64=true`；还原时恢复之前的驱动选项。
- 用户提供的 RX6000 `.7z` 导入全部四变体；重新打开库存、逐项哈希、嵌套目录应用、Verify、切换时使用原始备份检查兼容性、精确还原全部通过。没有加载或执行其中的 DLL。
- 窗口位置与最大化状态设置读回、中文资源、XAML 翻译键、带参数翻译、英文回退。
- 独立包 ID、数据目录、启动不迁移上游数据、关闭上游应用自更新、独立快捷方式与显示品牌、保留上游归属。

## 界面验证

Debug 实例使用 `UPSHIFT_TEST_DATA` 指向项目内的临时数据，不读取或改动正常游戏库。测试显卡为 Radeon RX 6800。

- 简体中文界面启动，系统深色外观生效。
- 将窗口移动到 `(140,110)`、大小设为 `1060×740`，正常关闭后重启，位置和大小完整恢复。
- 最大化关闭后重启仍最大化，恢复普通窗口后仍为之前的普通位置与大小。
- 通过仅在隔离 Debug 实例中启用的主题请求，验证运行期间浅色／深色切换和共享画刷更新；未修改 Windows 外观设置。
- 窄窗口设置搜索框保持正常高度，卡片控件转至说明下方；分类栏可横向滚动。
- 临时游戏的超分辨率页面显示社区模型及导入入口；标准模型下拉框逐项确认 Auto、FP8、INT8、INT8 RDNA 2、INT8 Lite。设置的 OptiScaler 分类已无全局模型默认值。
- 改名后重新启动隔离 Debug 实例，确认新图标、Upscaler Manager 标题、关于页上游归属和更新页“独立本地定制版／手动更新”。
- local.3：通过系统文件选择器选择用户已下载的真实 RX6000 `.7z`，确认显示“四个模型已导入”的成功对话框及导入不改游戏的说明；关闭后库存继续显示。
- local.3：实际点击 Exact → Apply，确认成功对话框显示 `4.1.2-exact-r2-cyboman`、manifest override 和文件哈希一致，刷新后为“此游戏已配置社区模型”。实际点击原始文件 → Restore，确认还原对话框、override 移除、原 DLL 精确哈希及驱动选项 `false` 恢复。
- local.3：在隔离嵌套路径放置版本为 `4.1.2.4555` 的模拟 DLL，根目录保留兼容旧副本。界面显示真实管理路径、实际／所需版本和中文阻止原因；四模型仍可查看，选择后 Apply 维持禁用。
- UI 测试夹具补齐可检测的 DX12 EXE 和稳定游戏 ID，保证应用后的重新扫描仍指向同一临时游戏。未启动夹具 EXE 或社区 DLL。

## 使用与交付

安装器为 `UpscalerManager-Setup-x64.exe`；便携包解压后使用 `Upscaler Manager.exe` 启动器；发布目录的主程序为 `UpscalerManager.exe`。自包含构建不要求另装 .NET。

Velopack 包 ID 是 `UpscalerManager.App`；安装目录为 `%LocalAppData%\UpscalerManager.App`，数据目录为 `%LocalAppData%\UpscalerManager`。标准设置变更和游戏修改由用户在应用内执行。

安装包结构检查通过：nuspec 的 id、title、mainExe、快捷方式 AUMID 分别为 `UpscalerManager.App`、`Upscaler Manager`、`UpscalerManager.exe`、`velopack.UpscalerManager.App`。发布 EXE 产品名称正确。Setup、便携启动器、主程序均有嵌入图标，更新包保留新图标，PRI 资源存在。未混入旧 `Upshift.exe`／`Upshift.dll` 或游戏用 AMD／NVIDIA DLL。

Debug／Release 编译无编译警告或错误。Velopack 提示工具有新版、包未签名，以及现有入口通过 `Main → Run` 调用其启动逻辑；沿用上游入口顺序以保留 helper／卸载分派，未改系统安全配置。

## 验证边界

- 真实社区包仅使用用户已下载的 `fsr4.1.2-cyboman-rx6000-2026-11-22.7z`，SHA-256 为 `4dfb9c0cec1267aae759ed787aaac70d5dd0ef1a8125fcb8cef259bcc24f0181`；未下载或打包修改版 AMD／NVIDIA 文件。RX7000、iGPU 和 ZIP 真实包未测。
- 旧替换回归的目标原 DLL 是带兼容版本信息的模拟文件；local.4 独立路径另使用实际官方缓存的代理和 `4.1.2.4555` 自带 DLL。所有测试均为文件事务，不证明游戏渲染兼容性。
- 未运行真实游戏，未测实际画质、性能、驱动 FSR 后端、受保护目录的 UAC 流程。
- 窗口恢复已实测；多显示器断开后的校正有实现，未实测拔插显示器。
- 中文覆盖本次纳入资源的界面文案；外部 Wiki、发行说明、项目名称和部分动态状态可保留原文。
- Release 包仅构建与文件完整性检查；隔离界面检查使用 Debug 构建，未为测试而启动使用正常数据的 Release 程序。
- 未运行安装器、创建远端 fork、推送代码或发布 GitHub Release。

## local.3 故障排查结论

对正常数据和游戏目录只做了只读检查。导入实际已经成功，四模型元数据存在，但三个游戏均没有社区 override。三个游戏的安装记录都管理 `OptiScaler\amd_fidelityfx_upscaler_dx12.dll`，其原始版本为 `4.1.2.4555`，不满足社区作者要求的 `4.1.1.2740`。《巫师三》和《2077》根目录另有兼容旧 DLL，不代表被管理的子目录副本兼容。

新版界面明确区分导入与应用：显示持久库存、管理路径及原始版本，提供 Apply／Restore 按钮和成功对话框。社区变体在游戏内通过 `*-cyboman` 运行时版本名识别，不会成为标准模型菜单的新条目。本轮没有替用户降级 OptiScaler，也没有修改真实游戏配置。
