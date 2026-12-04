using System.Diagnostics;
using System.Text.Json;
using SharpCompress.Archives;
using Upshift.Core.Detection;
using Upshift.Core.Hardware;
using Upshift.Core.Install;
using Upshift.Core.Models;
using Upshift.Core.Util;

namespace Upshift.Core.UserFiles;

public sealed record CommunityFsr4File(string Archive, string Variant, string Path, string Sha256, string Version)
{
    public string Kind => CommunityFsr4.KindPrefix + Archive + ":" + Variant;
    public string Label => $"Cyboman · {Variant} · {Archive}";
    public string ExpectedRuntimeVersion => "4.1.2" + (Variant.StartsWith("4.1.2l-", StringComparison.Ordinal) ? "l" : "")
        + "-" + (Variant.EndsWith("lossy", StringComparison.Ordinal) ? "lossy" : "exact") + "-"
        + (Archive switch { "rx6000" => "r2", "rx7000" => "r3", "igpu-rdna2" => "igpu-r2", _ => "igpu-r3" }) + "-cyboman";
}

/// <summary>A separately installed provider, with this game's settings before it was selected.</summary>
public sealed class CommunityFsr4Selection
{
    public string Kind { get; set; } = "";
    public string Path { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string? Version { get; set; }
    public bool UsesCustomProvider { get; set; } = true;
    public List<IniChange> SettingsBefore { get; set; } = new();
}

/// <summary>User-supplied, pinned archives from zgauthier2000/fsr4-shader-performance-overrides.
/// No network access or executable code is run. Only the four known DLL entries are imported.</summary>
public static class CommunityFsr4
{
    public const string ReleaseUrl = "https://github.com/zgauthier2000/fsr4-shader-performance-overrides/releases/tag/dll-2026-11-22";
    public const string KindPrefix = "fsr4-cyboman:";
    public const string DllName = "amd_fidelityfx_upscaler_dx12.dll";
    public const string ProviderName = "Cyboman";
    public static readonly string[] Variants = { "exact", "lossy", "4.1.2l-exact", "4.1.2l-lossy" };
    private static readonly Dictionary<string, string> Archives = new(StringComparer.OrdinalIgnoreCase)
    {
        ["4dfb9c0cec1267aae759ed787aaac70d5dd0ef1a8125fcb8cef259bcc24f0181"] = "rx6000",
        ["2d81d93647e5c78c04401cf1437bd706e2c634ac72ed051817571c5c98be7d15"] = "rx6000",
        ["bcd719dca0bfb791aec8987bad796eceb65fc887b3d1d45a4969d7b55e6f195d"] = "rx7000",
        ["734ad03724776cd79e324e97bee8b55bd645a79f8f79e57b580d6a5bb3f8e826"] = "rx7000",
        ["8dd65d22b20f968f0d6529716cbcd05b12ca93d8e543f1e878fc5e08bbb1099c"] = "igpu-rdna2",
        ["882e92490c46a37f4a63b60897f794b2016020e69d9a41a35ca8cf1238bf917a"] = "igpu-rdna2",
        ["0443047f44cbfb9670dbc719e069df77be37cabcde02b76176d59f682d79091d"] = "igpu-rdna3",
        ["d56a5c473b33ad7197beb52a09ee6a664abe6d84c29044068564c27962912e7d"] = "igpu-rdna3"
    };

    public static CommunityFsr4Selection? InUse(InstallManifest manifest)
    {
        if (manifest.CommunityFsr4 is { } provider) return provider;
        var legacy = manifest.Overrides?.FirstOrDefault(o => o.Kind.StartsWith(KindPrefix, StringComparison.Ordinal));
        return legacy is null ? null : new CommunityFsr4Selection
        {
            Kind = legacy.Kind, Path = legacy.Path, Sha256 = legacy.Sha256, Version = legacy.Version, UsesCustomProvider = false
        };
    }
    private static string Folder(string dataDir) => Path.Combine(dataDir, "user-files", "community-fsr4");

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long Size, DateTime Write, bool Supported)> ProviderSupport = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Inspect the installed proxy as data. Never load it or a community DLL to detect support.</summary>
    public static bool SupportsCustomProvider(string target, InstallManifest manifest, IniFile ini)
    {
        if (!ini.Has("Upscalers", "Dx12Upscaler") || !ini.Has("Libraries", "OptiDllPath")) return false;
        var path = Path.GetFullPath(Path.Combine(target, manifest.ProxyName));
        if (!PathUtil.IsSameOrInside(path, Path.GetFullPath(target))) return false;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;
            if (ProviderSupport.TryGetValue(path, out var cached) && cached.Size == info.Length && cached.Write == info.LastWriteTimeUtc) return cached.Supported;
            var bytes = File.ReadAllBytes(path);
            var supported = bytes.AsSpan().IndexOf("Can't load custom upscaler %s"u8) >= 0
                && bytes.AsSpan().IndexOf("Loaded custom {} from {}"u8) >= 0;
            ProviderSupport[path] = (info.Length, info.LastWriteTimeUtc, supported);
            return supported;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>CustomProviders::Root uses OptiDllPath, not necessarily the game's exe folder.</summary>
    public static string? ProviderPath(string target, IniFile ini)
    {
        var configured = ini.Get("Libraries", "OptiDllPath");
        var root = string.IsNullOrWhiteSpace(configured) || configured.Equals("auto", StringComparison.OrdinalIgnoreCase)
            ? Directory.Exists(Path.Combine(target, "OptiScaler")) ? Path.Combine(target, "OptiScaler") : target
            : Path.GetFullPath(configured, Path.GetFullPath(target));
        var path = Path.GetFullPath(Path.Combine(root, "custom", ProviderName, "ffx", DllName));
        return PathUtil.IsSameOrInside(path, Path.GetFullPath(target)) ? Path.GetRelativePath(target, path) : null;
    }

    public static bool IsProviderPath(string relative) => !Path.IsPathRooted(relative)
        && !relative.Replace('\\', '/').Split('/').Any(p => p is ".." or "." or "")
        && ("/" + relative.Replace('\\', '/')).EndsWith("/custom/" + ProviderName + "/ffx/" + DllName, StringComparison.OrdinalIgnoreCase);

    public static bool IsSelected(IniFile ini, InstallManifest manifest) => manifest.CommunityFsr4 is null
        ? InUse(manifest) is not null : string.Equals(ini.Get("Upscalers", "Dx12Upscaler"), ProviderName, StringComparison.OrdinalIgnoreCase);

    public static bool ConfiguredFileMatches(string target, InstallManifest manifest) => InUse(manifest) is { } active
        && File.Exists(Path.Combine(target, active.Path)) && OptiScalerInstaller.Sha256(Path.Combine(target, active.Path)) == active.Sha256;

    public static List<IniSetting> RestoreSettings(CommunityFsr4Selection selection, IniFile ini) => selection.SettingsBefore
        .Where(s => string.Equals(ini.Get(s.Section, s.Key), s.Current, StringComparison.Ordinal))
        .Select(s => new IniSetting(s.Section, s.Key, s.Original)).ToList();

    /// <summary>One recorded transaction: copy a provider (or restore the legacy override), settings, manifest and rollback.</summary>
    public static InstallPlan CreatePlan(GameInfo game, GpuInfo? gpu, InstallManifest manifest, IniFile ini, CommunityFsr4File? model, string dataDir)
    {
        var target = game.TargetDir ?? throw new InvalidOperationException("This game has no installation folder.");
        var active = InUse(manifest);
        if (model is not null && (WhyNot(game, gpu, manifest) ?? Validate(model, dataDir)) is { } problem) throw new InvalidOperationException(problem);
        var custom = model is not null && SupportsCustomProvider(target, manifest, ini);
        var values = active is { UsesCustomProvider: true } ? RestoreSettings(active, ini) : new List<IniSetting>();
        if (model is null && active is { UsesCustomProvider: false })
        {
            values.AddRange(Settings(ini, false));
            values.AddRange(OptiScalerOptions.Fsr411bSettings(false));
            values.Add(new("Upscalers", "Dx12Upscaler", null));
            values.Add(new("FSR", "UpscalerIndex", null));
        }
        CommunityFsr4Selection? selection = null;
        if (model is not null)
        {
            var desired = OptiScalerOptions.ForIni(Settings(ini, true), ini);
            desired.Insert(0, new("Upscalers", "Dx12Upscaler", custom ? ProviderName : "fsr31"));
            desired.Add(new(custom ? ProviderName : "FSR", "UpscalerIndex", "0"));
            if (custom)
                foreach (var key in new[] { "FfxDx12Path", "FfxDx12SRPath" })
                    if (ini.Has("Libraries", key)) desired.Add(new("Libraries", key, "auto"));
            // Switching variants must retain the snapshot from before the first activation.
            values = desired;
            if (custom)
            {
                selection = new CommunityFsr4Selection
                {
                    Kind = model.Kind, Path = ProviderPath(target, ini)!, Sha256 = model.Sha256, Version = model.ExpectedRuntimeVersion,
                    SettingsBefore = manifest.CommunityFsr4?.SettingsBefore ?? desired.Select(s => new IniChange
                    {
                        Section = s.Section, Key = s.Key, Current = s.Value,
                        Original = active is { UsesCustomProvider: false }
                            && manifest.IniChanges.FirstOrDefault(c => c.Section == s.Section && c.Key == s.Key) is { } old
                            ? old.Original : ini.Get(s.Section, s.Key)
                    }).ToList()
                };
            }
        }
        return new InstallPlan
        {
            Operation = InstallOperation.Configure, GameId = game.Id, GameName = game.Name, TargetDir = target, IniSettings = values,
            AddFileFrom = custom ? model!.Path : null, AddFileAs = selection?.Path,
            RemoveFile = active is { UsesCustomProvider: true } ? active.Path : null,
            RemoveOverride = active is { UsesCustomProvider: false } ? active.Path : null,
            OverrideFrom = model is not null && !custom ? model.Path : null,
            OverrideAs = model is not null && !custom ? OptiScalerOptions.FsrUpscalerPath(manifest) : null,
            OverrideKind = model is not null && !custom ? model.Kind : null,
            ChangeCommunityFsr4 = true, CommunityFsr4 = selection
        };
    }

    public static string? OriginalVersion(string targetDir, InstallManifest manifest) =>
        OptiScalerOptions.FsrUpscalerPath(manifest) is { } dll
            ? FileVersions.Read(Path.Combine(targetDir, manifest.OverrideFor(dll)?.Backup ?? dll)) : null;

    /// <summary>The model is embedded in the replacement DLL, not a standard Fsr4Model menu entry.</summary>
    public static List<IniSetting> Settings(IniFile ini, bool on)
    {
        var settings = on ? OptiScalerOptions.Fsr411bSettings(true) : new List<IniSetting>();
        if (on && Fsr4Models.Supported(ini)) settings.AddRange(Fsr4Models.Settings(Fsr4Models.Auto));
        // The DLL should supply FSR, rather than the driver's amdxc64 provider, when this build supports that switch.
        if (ini.Has("FSR", "Fsr4DoNotLoadAmdxc64")) settings.Add(new("FSR", "Fsr4DoNotLoadAmdxc64", on ? "true" : null));
        return settings;
    }

    public static string RecommendedArchive(GpuInfo? gpu) => gpu?.Vendor == GpuVendor.Amd
        ? gpu.Generation.StartsWith("RDNA 2", StringComparison.OrdinalIgnoreCase) ? gpu.IsIntegrated ? "igpu-rdna2" : "rx6000"
            : gpu.Generation.StartsWith("RDNA 3", StringComparison.OrdinalIgnoreCase) && !gpu.IsIntegrated ? "rx7000" : "igpu-rdna3"
        : "igpu-rdna3";

    public static string? WhyNot(GameInfo game, GpuInfo? gpu, InstallManifest manifest)
    {
        if (game.HasAntiCheat) return "Community FSR 4 is blocked in games with anti-cheat.";
        if (!game.Api.HasFlag(GraphicsApi.D3D12)) return "Community FSR 4 needs a DirectX 12 game.";
        if (gpu?.Vendor == GpuVendor.Amd && (gpu.Generation.StartsWith("RDNA 4", StringComparison.OrdinalIgnoreCase)
            || gpu.Generation is "RDNA 1" or "Vega" or "Polaris")) return "The author does not support this Radeon generation.";
        if (HelixSr3.IsScaler(manifest)) return "Switch back from HelixSR before using a community FSR 4 model.";
        if (manifest.Added.Concat(manifest.Replaced).Any(f => Path.GetFileName(f.Path).Equals("amdxcffx64.dll", StringComparison.OrdinalIgnoreCase)))
            return "Turn off the other FSR file override first.";
        var ini = IniFile.Load(Path.Combine(game.TargetDir!, "OptiScaler.ini"));
        if (SupportsCustomProvider(game.TargetDir!, manifest, ini))
        {
            if (ProviderPath(game.TargetDir!, ini) is not { } providerPath) return "The custom provider folder must be inside this game's installation folder.";
            if (File.Exists(Path.Combine(game.TargetDir!, providerPath)) && !string.Equals(manifest.CommunityFsr4?.Path, providerPath, StringComparison.OrdinalIgnoreCase))
                return "This Cyboman provider file is not managed by this app. Move it out before applying a model.";
            if (manifest.Overrides?.Any(o => !o.Kind.StartsWith(KindPrefix, StringComparison.Ordinal)
                && Path.GetFileName(o.Path).Equals(DllName, StringComparison.OrdinalIgnoreCase)) == true) return "Turn off the other FSR file override first.";
            return null;
        }
        if (OptiScalerOptions.FsrUpscalerPath(manifest) is not { } dll) return "This OptiScaler has no DirectX 12 FSR upscaler DLL.";
        var existing = manifest.OverrideFor(dll);
        if (existing is not null && !existing.Kind.StartsWith(KindPrefix, StringComparison.Ordinal)) return "Turn off the other FSR file override first.";
        var original = Path.Combine(game.TargetDir!, existing?.Backup ?? dll);
        // The author only supports replacing this ABI/version, including on newer OptiScaler builds.
        if (FileVersions.Read(original) is not { } version || !Version.TryParse(version, out var parsed) || parsed != new Version(4, 1, 1, 2740))
            return "This build has no detected custom FSR provider loader. Legacy replacement requires DLL 4.1.1.2740; use a current OptiScaler test build for separate loading.";
        return null;
    }

    public static IReadOnlyList<CommunityFsr4File> Files(string dataDir)
    {
        var root = Folder(dataDir);
        if (!Directory.Exists(root)) return Array.Empty<CommunityFsr4File>();
        var files = new List<CommunityFsr4File>();
        foreach (var metadata in Directory.EnumerateFiles(root, "model.json", SearchOption.AllDirectories))
        {
            try
            {
                var file = JsonSerializer.Deserialize<CommunityFsr4File>(File.ReadAllText(metadata));
                if (file is not null && Variants.Contains(file.Variant) && PathUtil.IsSameOrInside(Path.GetFullPath(file.Path), Path.GetFullPath(root))
                    && File.Exists(file.Path)) files.Add(file);
            }
            catch (Exception ex) when (ex is IOException or JsonException or ArgumentException) { }
        }
        return files;
    }

    public static async Task<IReadOnlyList<CommunityFsr4File>> ImportAsync(string dataDir, string archivePath)
    {
        if (new FileInfo(archivePath).Length > 150L * 1024 * 1024) throw new InvalidDataException("The community FSR archive is too large.");
        var hash = await Task.Run(() => OptiScalerInstaller.Sha256(archivePath));
        if (!Archives.TryGetValue(hash, out var family)) throw new InvalidDataException("This is not a verified Cyboman dll-2026-11-22 archive. Get the original .7z or .zip from the author's release page.");
        return await Task.Run<IReadOnlyList<CommunityFsr4File>>(() =>
        {
            using var archive = ArchiveFactory.Open(archivePath);
            var prepared = new List<(string Variant, byte[] Bytes)>();
            foreach (var variant in Variants)
            {
                var candidates = archive.Entries.Where(e => !e.IsDirectory && (e.Key ?? "").Replace('\\', '/').TrimStart('/').EndsWith(variant + "/" + DllName, StringComparison.OrdinalIgnoreCase)
                    && (e.Key ?? "").Replace('\\', '/').Split('/').Contains(variant)).ToList();
                if (candidates.Count != 1 || candidates[0].Size > 64L * 1024 * 1024) throw new InvalidDataException("The archive does not contain the four expected FSR models.");
                using var stream = candidates[0].OpenEntryStream();
                using var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                prepared.Add((variant, bytes.ToArray()));
            }
            var imported = new List<CommunityFsr4File>();
            foreach (var (variant, bytes) in prepared)
            {
                var folder = Path.Combine(Folder(dataDir), family, variant);
                Directory.CreateDirectory(folder);
                var dll = Path.Combine(folder, DllName);
                File.WriteAllBytes(dll + ".tmp", bytes);
                if (PeReader.TryRead(dll + ".tmp") is not { Is64Bit: true }) throw new InvalidDataException("The imported model is not a 64-bit DLL.");
                File.Move(dll + ".tmp", dll, overwrite: true);
                var info = new CommunityFsr4File(family, variant, dll, OptiScalerInstaller.Sha256(dll), FileVersionInfo.GetVersionInfo(dll).ProductVersion ?? "4.1.2");
                File.WriteAllText(Path.Combine(folder, "model.json"), JsonSerializer.Serialize(info));
                imported.Add(info);
            }
            return imported;
        });
    }

    public static string? Validate(CommunityFsr4File file, string dataDir) =>
        !PathUtil.IsSameOrInside(Path.GetFullPath(file.Path), Path.GetFullPath(Folder(dataDir)))
        || !File.Exists(file.Path) || OptiScalerInstaller.Sha256(file.Path) != file.Sha256 ? "The imported community FSR file changed. Import the archive again." : null;
}
