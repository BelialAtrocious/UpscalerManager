# Cyboman：保留新版 OptiScaler 的独立后端接入

核实日期：2026-12-04。此文记录 local.4 的设计、上游证据和验证边界，供没有聊天上下文的维护者使用。

## 用户操作

1. 保留当前支持自定义 FFX 超分器的 OptiScaler 测试构建，不需要安装旧版。
2. 已导入 `dll-2026-11-22` 压缩包的用户无需重新导入；原四模型库存继续使用。
3. 在每个游戏的“超分辨率 → 社区 FSR 4 模型”选择 `exact` 或 `lossy`，点击“将社区模型应用到此游戏”。Lite 两个变体仍可选择。
4. 页面显示独立后端路径；上方超分器显示 `Cyboman`。重启游戏，载入存档后用 Insert 查看其 FSR 版本是否为所选 `*-cyboman`。
5. 选择“关闭（恢复此前的超分设置）”，点击关闭按钮，移除独立后端并恢复启用前的设置。直接改选其他普通超分器或 HelixSR 也会移除独立后端。

这是实验性加载路径。管理器能确认文件、哈希和 ini 配置；只有游戏日志和实际画面能确认运行时加载成功。仍限作者支持的 GPU 和 DX12 游戏，RDR2 必须实际选择 DX12。

## 证据与不能据此推断的部分

- [AMDNR Alpha0.3.5.8.30 发布说明](https://github.com/3zwr1/AMD-NR---OptiScaler/releases/tag/Alpha0.3.5.8.30)：2026-12-01 发布，Fast FSR 4 使用 `dll-2026-11-22`、FSR 4.1.2 INT8，简化为 Off / Exact / Lossy。这里只参考交互和组件分离思路。
- 本次核对 AMDNR 发布标签目标 `f1fbfac5846987aae5adbf41a980aea82006a11d` 与主分支 `4c47511d8afe26da5bd503c51c8163b9e36a2688` 能取得的相关公开文本源码，未定位到足以完整还原此版 Fast FSR 的实现。不能把旧的 Fsr4ForceModel 代码说成其最新 Exact/Lossy 实现，也不能声称本项目逐行复刻了 AMDNR 的内部机制。Launcher 源码有只读、不可复用声明；本次没有复制其实现。
- [OptiScaler CustomProviders.h（固定提交）](https://github.com/optiscaler/OptiScaler/blob/9e0e8b718349e7bf2ea01540db07bc8a1043e744/OptiScaler/misc/CustomProviders.h)：明确声明 `custom/<name>/ffx`，Root 为 `MainDllPath/custom`，标准 DX12 DLL 名为 `amd_fidelityfx_upscaler_dx12.dll`，文件夹名称可以直接作为超分器名称。
- [同提交 FFXFeature.cpp](https://github.com/optiscaler/OptiScaler/blob/9e0e8b718349e7bf2ea01540db07bc8a1043e744/OptiScaler/upscalers/ffx/FFXFeature.cpp) 与 [FFXFeature_Dx12.cpp](https://github.com/optiscaler/OptiScaler/blob/9e0e8b718349e7bf2ea01540db07bc8a1043e744/OptiScaler/upscalers/ffx/FFXFeature_Dx12.cpp)：自定义模块直接查询自己的版本并创建自己的 context，不通过普通 SDK／驱动版本列表选取后端。
- [同提交 FfxApi_Proxy.h](https://github.com/optiscaler/OptiScaler/blob/9e0e8b718349e7bf2ea01540db07bc8a1043e744/OptiScaler/proxies/FfxApi_Proxy.h)：自定义 context 后续 dispatch/configure/destroy 路由回该模块；自定义模块与普通 SDK 模块分开处理。
- [同提交 OptiScaler.ini](https://github.com/optiscaler/OptiScaler/blob/9e0e8b718349e7bf2ea01540db07bc8a1043e744/OptiScaler.ini)：自定义超分器用自身文件夹名下的 `UpscalerIndex`，独立于 `[FSR] UpscalerIndex`；默认主 DLL 路径为存在时的 `OptiScaler/` 子目录，否则为代理 DLL 目录。
- 本机只读检查：三个游戏记录已是 `nightly-20261204`；本机缓存的 OptiScaler ProductVersion 为 `10.0.0-dev (9e0e8b71) (20261204_045940)`，并包含自定义超分器加载标识。不能继续沿用之前的 nightly-20261203 机器状态。
- [Cyboman 作者 README](https://github.com/zgauthier2000/fsr4-shader-performance-overrides/blob/main/README.md) 的 `4.1.1.2740` 要求仍适用于其文档中的原位 DLL 替换路径。本项目不取消旧替换模式的检查；新版使用的是 OptiScaler 的独立 FFX API provider 路径。该机制证据不能替代真实游戏渲染测试。

## 文件和配置契约

默认新版布局：

```text
<游戏 EXE 目录>/dxgi.dll                              保留新版 OptiScaler
<游戏 EXE 目录>/OptiScaler/amd_fidelityfx_upscaler_dx12.dll  保留自带 FSR
<游戏 EXE 目录>/OptiScaler/custom/Cyboman/ffx/amd_fidelityfx_upscaler_dx12.dll
<游戏 EXE 目录>/.upshift/manifest.json
```

`[Libraries] OptiDllPath` 有显式值时按它解析；默认无 `OptiScaler/` 子目录时在 EXE 目录下创建 `custom/Cyboman/ffx`。拒绝游戏目标目录以外的路径以及未记录、已有的同名 provider 文件。不要把自定义目录内的 DLL 识别为 OptiScaler 的 stock DLL。

```ini
[Upscalers]
Dx12Upscaler=Cyboman
[Cyboman]
UpscalerIndex=0
```

只查询该独立 DLL 的第一个版本，不把普通 `[FSR] UpscalerIndex=0` 当成“FSR 4.1.1”的永久编号。开启时启用支持的 INT8 开关、标准 `Fsr4Model=auto`、已有的 `Fsr4DoNotLoadAmdxc64=true`，并将支持的普通 FFX 路径设为 auto，以退出 HelixSR 的旧式路径重定向。快照保存各键启用前的实际值；变体切换保留首次快照，关闭时仅还原仍与本程序写入值一致的键，保留之后的外部设置修改。

manifest 的可选 `CommunityFsr4` 记录包含变体 Kind、独立文件相对路径、SHA-256、预期运行时版本及 `SettingsBefore`。文件本身通过原有 `Added`／`CreatedFolders` 追踪。Configure 使用既有回滚链原子地处理设置、文件和记录；不把独立后端伪装成覆盖项。

旧版 `Overrides` 的 `fsr4-cyboman:*` 仍能读回和还原。切换到支持的独立模式时，同一事务先还原 override 备份，再添加 provider。旧记录没有启用前的完整快照，只能使用旧 manifest 的原始配置记录作为迁移还原值。

普通升级保留 provider 文件、记录和自定义版本索引，撤销升级使用原有快照。切换到没有自定义 loader 的构建会在写入前拒绝；新布局改变 provider 根目录时升级回滚，提示先关闭社区后端再升级。Repair 不会用 stock DLL 修复社区 DLL，缺失时保留所有权记录供重新应用；补回缺失 ini 时保留自定义索引。

## 安全与验证

- 仅接受原有固定哈希、用户主动提供的压缩包，不新增自动下载源；没有下载 AMDNR 安装器或其中的修改版 DLL。
- loader 检测只读取已安装代理 DLL 的字节标识和 ini 形状，按文件长度／修改时间缓存；不调用 LoadLibrary。未知构建可能被保守判为不支持，需更新检测和测试，不能仅凭 nightly 日期放行。
- 仍保留反作弊、GPU 代际、DX12、其他文件覆盖冲突、游戏目录边界和哈希检查。
- 回归可选参数 `--optiscaler-source <已存在的官方解压缓存>` 只读取三份文件建立 `.scratch` 夹具，不修改原缓存、不执行代理或模型 DLL；`--community-archive <已有包>` 沿用固定哈希导入。未指定官方缓存时使用明确的模拟 loader 标识，不声称其是实际 OptiScaler。
- 回归覆盖：旧替换检查、四变体、原文件加写锁时的独立安装、配置快照、更新／撤销／修复、文件锁失败回滚、修改文件拒绝删除、HelixSR 互斥、卸载和游戏存档保留。
- 本轮没有修改真实游戏，没有实际启动新安装器或测试游戏画面、性能、画质及 UAC。具体通过项和界面证据见 `LOCAL-VALIDATION.md`。
