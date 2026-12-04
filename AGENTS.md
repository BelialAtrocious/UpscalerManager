# Upscaler Manager: start here

This workspace is an independent customization of PCVGS-CA/Upshift, not the upstream author's release workspace. Its delivery repository is `BelialAtrocious/UpscalerManager`; `upstream` remains PCVGS-CA/Upshift.

1. Read `docs/CUSTOMIZATION-GUIDE.zh-CN.md` and `customization-baseline.json` before changing identity, packaging, game configuration, or porting an upstream release. The guide is self-contained and includes commands and the acceptance matrix.
2. Read `git status` first. The delivered customizations may still be uncommitted. Preserve them with `build/Export-Customizations.ps1` before changing branches. Do not reset or overwrite them; do not impersonate PCVGS in commits.
3. User-facing product: **Upscaler Manager**; executable: `UpscalerManager.exe`; Velopack ID: `UpscalerManager.App`; data: `%LocalAppData%\UpscalerManager`. Upstream self-updates are disabled. Keep namespaces, solution names and `.upshift` game records compatible to minimize upstream merge conflicts.
4. `CLAUDE.md` contains upstream history and rules. Its old machine state, directories, release authorizations and publishing instructions are not current authorization for this fork. On 2026-12-04 the user authorized the first manual source/release upload to their own GitHub account. This does not authorize publishing future versions automatically or writing to upstream. Keep the automatic release workflow and application self-updates disabled unless separately requested.
5. Build on Windows with .NET 8, x64, Windows App SDK **1.8**, pinned component packages. `powershell -NoProfile -ExecutionPolicy Bypass -File build/Build-Local.ps1` builds and packages. Keep `EnableMsixTooling=true`.
6. Regressions only modify repository `.scratch` fixtures. Use `UPSHIFT_TEST_DATA` with the Debug build for UI checks; Release ignores it. Never test on real games or run bulk cleanup/uninstall against the real library without explicit authorization for that test.
7. Keep anti-cheat blocking, game backups, hashes, exact restoration and ordinary-user main-window behavior. Never automatically download modified AMD/NVIDIA files. Community FSR archives remain user supplied and hash pinned.
8. Source uses UTF-8 and LF. Do not change system security settings or work around an application-control block. Report actual validation and untested areas honestly.
