using System.Text;
using System.Text.Json;
using Upshift.Core.Artwork;
using Upshift.Core.Catalog;
using Upshift.Core.Detection;
using Upshift.Core.Hardware;
using Upshift.Core.Install;
using Upshift.Core.Localization;
using Upshift.Core.Models;
using Upshift.Core.Services;
using Upshift.Core.UserFiles;
using Upshift.Core.Util;

// Only fixtures inside the repository are changed. Run from the repository root.
var root = Path.GetFullPath(Path.Combine(".scratch", "regression-" + Guid.NewGuid().ToString("N")));
Directory.CreateDirectory(root);
var checks = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    checks++;
}
string Fixture(string relative)
{
    var file = Path.GetFullPath(Path.Combine(root, relative));
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    if (Path.GetExtension(file) == ".exe")
    {
        var bytes = new byte[1024];
        using var writer = new BinaryWriter(new MemoryStream(bytes));
        writer.Write((ushort)0x5A4D);
        writer.BaseStream.Position=0x3C; writer.Write(0x80);
        writer.BaseStream.Position=0x80; writer.Write(0x00004550);
        writer.Write((ushort)0x8664); writer.Write((ushort)1);
        writer.BaseStream.Position=0x94; writer.Write((ushort)0xF0); writer.Write((ushort)0x2022);
        writer.Write((ushort)0x20B);
        writer.BaseStream.Position=0x98+108; writer.Write(16);
        writer.BaseStream.Position=0x188+8; writer.Write(512); writer.Write(0x1000); writer.Write(512); writer.Write(512);
        File.WriteAllBytes(file,bytes);
    }
    else File.Copy(typeof(Program).Assembly.Location, file, true);
    return file;
}

var dx11 = Fixture("witcher/bin/x64/witcher3.exe");
var dx12 = Fixture("witcher/bin/x64_dx12/witcher3.exe");
Check(GraphicsApiDetector.Detect(dx12, Path.Combine(root,"witcher")) == GraphicsApi.D3D12, "Witcher DX12");
Check(GraphicsApiDetector.Detect(dx11, Path.Combine(root,"witcher")) == GraphicsApi.D3D11, "Witcher DX11");
var discovered = new DiscoveredGame("The Witcher 3", Path.Combine(root,"witcher"), GameSourceKind.Gog, ExePath: dx11);
Check(GameAnalyzer.Analyze(discovered, CancellationToken.None).ExePath == dx12, "DX11 launcher hint must not hide DX12 renderer");
Check(GameAnalyzer.Analyze(discovered, CancellationToken.None, dx11).Api == GraphicsApi.D3D11, "Explicit DX11 override wins");
var rdr = Fixture("rdr/RDR2.exe");
Check(GraphicsApiDetector.Detect(rdr,Path.GetDirectoryName(rdr)!) == (GraphicsApi.D3D12 | GraphicsApi.Vulkan), "RDR2 supported APIs");
Check(GraphicsApiDetector.Detect(Fixture("cp/Cyberpunk2077.exe"),Path.Combine(root,"cp")) == GraphicsApi.D3D12,"Cyberpunk DX12");
var dynamic = Fixture("dynamic/game.exe");
using (var stream = new FileStream(dynamic,FileMode.Append))
{
    stream.Write(new byte[128 * 1024 - (int)(stream.Position % (128 * 1024)) - 4]);
    stream.Write(Encoding.ASCII.GetBytes("vulkan-1.dll\0"));
    stream.Write(Encoding.Unicode.GetBytes("d3d12.dll\0"));
}
Check(GraphicsApiDetector.Detect(dynamic,Path.GetDirectoryName(dynamic)!).HasFlag(GraphicsApi.Vulkan),"Dynamic API across buffer boundary");
Check(GraphicsApiDetector.Detect(dynamic,Path.GetDirectoryName(dynamic)!).HasFlag(GraphicsApi.D3D12),"UTF16 dynamic API");
var plain = Fixture("plain/game.exe");
File.Copy(dynamic,Path.Combine(Path.GetDirectoryName(plain)!,"dxgi.dll"));
Check(GraphicsApiDetector.Detect(plain,Path.GetDirectoryName(plain)!) == GraphicsApi.None,"Do not infer renderer from proxy mods");
var cached = new GameInfo { ExePath = dx12, InstallDir = Path.Combine(root,"witcher"), Api=GraphicsApi.None };
GameAnalyzer.RefreshQuick(cached);
Check(cached.Api == GraphicsApi.D3D12,"Fix cached API without full scan");

Check(ArtworkFinder.SteamAppId(new GameInfo { Name="Wrong title", Source=GameSourceKind.Steam, SourceId="1091500" }) == "1091500","Use Steam identity");
Check(ArtworkFinder.SteamAppId(new GameInfo { Name="Cyberpunk 2077: Ultimate Edition", Source=GameSourceKind.Gog }) == "1091500","Cyberpunk GOG canonical cover");
Check(ArtworkFinder.SteamAppId(new GameInfo { Name="赛博朋克2077", Source=GameSourceKind.Manual }) == "1091500","Cyberpunk Chinese alias");
Check(ArtworkFinder.SteamAppId(new GameInfo { Name="Cyberpunk 2077: Phantom Liberty" }) is null,"DLC is not the base game");
Check(!NameMatch.SameNumbers("Cyberpunk 2077","Cyberpunk 2020"),"Different numeric titles must not match");
Check(NameMatch.Similarity("Cyberpunk 2077: Ultimate Edition","Cyberpunk 2077") == 1,"Edition suffix");

var data = Path.Combine(root,"data");
Directory.CreateDirectory(data);
var image = Path.Combine(root,"custom.jpg");
File.WriteAllText(image,"custom fixture");
await File.WriteAllTextAsync(Path.Combine(data,"library.json"),JsonSerializer.Serialize(new[]
{
    new GameInfo { Id="cached", Name="Cyberpunk 2077", InstallDir=Path.Combine(root,"cp"), ArtworkPath=image, ArtworkSource="Steam store", CustomArtworkPath=image },
    new GameInfo { Id="steam", Name="Local Steam", InstallDir=Path.Combine(root,"cp"), ArtworkPath=image, ArtworkSource="Steam" }
}));
var library = new GameLibraryService(data);
var games = await library.LoadCachedAsync();
Check(games[0].ArtworkPath is null && games[0].CustomArtworkPath == image,"Migrate automatic cover, preserve custom");
Check(games[1].ArtworkPath == image,"Preserve Steam local artwork");

var source = Path.Combine(root,"source");
Fixture("source/OptiScaler.dll");
Fixture("source/amd_fidelityfx_upscaler_dx12.dll");
await File.WriteAllTextAsync(Path.Combine(source,"OptiScaler.ini"),"[FSR]\nFsr4Model=auto\nFsr4GpuSupport=auto\nFsr4DoNotLoadAmdxc64=false\nUpscalerIndex=0\n[Upscalers]\nDx12Upscaler=fsr31\n");
var target = Path.Combine(root,"game");
Directory.CreateDirectory(target);
File.WriteAllText(Path.Combine(target,"save.dat"),"keep my save");
var log = new InstallLog(data);
var installed = OptiScalerInstaller.Install(new InstallPlan { TargetDir=target,SourceDir=source,GameId="fixture",ProxyName="dxgi.dll",Version="test" },log);
Check(installed.Success,"Install fixture: " + installed.Message);
var second = Path.Combine(root,"second-game");
Directory.CreateDirectory(second);
Check(OptiScalerInstaller.Install(new InstallPlan { TargetDir=second, SourceDir=source, GameId="second",ProxyName="dxgi.dll" },log).Success,"Second independent fixture");
var uiExe = Fixture("second-game/FsrModelLab.exe");
using (var stream = new FileStream(uiExe, FileMode.Append)) stream.Write(Encoding.ASCII.GetBytes("d3d12.dll\0"));
var uiGame = GameAnalyzer.Analyze(new DiscoveredGame("FSR Model Lab", second, GameSourceKind.Manual), CancellationToken.None);
Check(uiGame.TargetDir == second && uiGame.Api == GraphicsApi.D3D12, "UI fixture keeps a detected DX12 target after reanalysis");
var iniPath = Path.Combine(target,"OptiScaler.ini");
foreach (var choice in Enum.GetValues<Fsr4ModelChoice>())
{
    var value = Fsr4Models.Value(choice,null,GraphicsApi.D3D12,null)!;
    var result = OptiScalerInstaller.Configure(new InstallPlan { TargetDir=target,IniSettings=Fsr4Models.Settings(value) },log);
    Check(result.Success,"Save model " + choice);
    Check(Fsr4Models.Current(IniFile.Load(iniPath)) == choice,"Round-trip exact model " + choice);
    Check(IniFile.Load(Path.Combine(second,"OptiScaler.ini")).Get("FSR","Fsr4Model") == "auto","Other game unchanged " + choice);
}
Check(Fsr4Models.Offered(null,GraphicsApi.D3D12,null).Count == 5,"All explicit 1.6 model choices");
Check(!Fsr4Models.Supported(IniFile.Parse("[FSR]\nFsr4Update=auto\n")),"Old builds do not invent Fsr4Model");

var modelPath = Fixture("data/user-files/community-fsr4/rx6000/exact/amd_fidelityfx_upscaler_dx12.dll");
using (var stream = new FileStream(modelPath,FileMode.Append)) stream.Write(Encoding.ASCII.GetBytes("community-fixture"));
var model = new CommunityFsr4File("rx6000","exact",modelPath,OptiScalerInstaller.Sha256(modelPath),"4.1.2-exact-r2-cyboman");
var manifest = OptiScalerInstaller.ReadManifest(target)!;
var game = new GameInfo { TargetDir=target, InstallDir=target, Api=GraphicsApi.D3D12 };
Check(CommunityFsr4.WhyNot(game,null,manifest) is null,"Compatible ABI accepted");
var rdna4 = new GpuInfo("RX 9070 XT", GpuVendor.Amd, 0x1002, 0, null, "RDNA 4", false);
Check(CommunityFsr4.WhyNot(game,rdna4,manifest) is not null,"RX9000 blocked");
game.AntiCheat.Add("EasyAntiCheat");
Check(CommunityFsr4.WhyNot(game,null,manifest) is not null,"Anti-cheat blocked");
game.AntiCheat.Clear();
var originalHash = OptiScalerInstaller.Sha256(Path.Combine(target,CommunityFsr4.DllName));
Check(OptiScalerInstaller.Configure(new InstallPlan { TargetDir=target, OverrideFrom=model.Path, OverrideAs=CommunityFsr4.DllName,OverrideKind=model.Kind },log).Success,"Apply community model via recorded override");
manifest=OptiScalerInstaller.ReadManifest(target)!;
Check(CommunityFsr4.InUse(manifest)?.Kind == model.Kind,"Exact community variant recorded per game");
Check(OptiScalerInstaller.Verify(target).Count == 0,"Community override isn't a repair problem");
var lossyPath=Fixture("data/user-files/community-fsr4/rx6000/lossy/amd_fidelityfx_upscaler_dx12.dll");
File.AppendAllText(lossyPath,"lossy fixture");
Check(OptiScalerInstaller.Configure(new InstallPlan { TargetDir=target,RemoveOverride=CommunityFsr4.DllName,OverrideFrom=lossyPath,
    OverrideAs=CommunityFsr4.DllName,OverrideKind=CommunityFsr4.KindPrefix+"rx6000:lossy" },log).Success,"Switch community variant in one recorded change");
Check(CommunityFsr4.InUse(OptiScalerInstaller.ReadManifest(target)!)?.Kind.EndsWith(":lossy") == true,"Switched variant survives reading manifest");
Check(OptiScalerInstaller.Verify(target).Count == 0,"Switched variant verifies");
Check(CommunityFsr4.Validate(model,data) is null,"Imported model hash accepted");
File.AppendAllText(modelPath,"changed");
Check(CommunityFsr4.Validate(model,data) is not null,"Changed imported model refused");
Check(OptiScalerInstaller.Configure(new InstallPlan { TargetDir=target,RemoveOverride=CommunityFsr4.DllName },log).Success,"Restore stock model");
Check(OptiScalerInstaller.Sha256(Path.Combine(target,CommunityFsr4.DllName)) == originalHash,"Stock DLL restored byte for byte");
Check(OptiScalerInstaller.Configure(new InstallPlan { TargetDir=target,OverrideFrom=lossyPath,OverrideAs=CommunityFsr4.DllName,
    OverrideKind=CommunityFsr4.KindPrefix+"rx6000:lossy" },log).Success,"Community model active for uninstall");
try { await CommunityFsr4.ImportAsync(data,image); throw new Exception("Unverified archive was accepted"); }
catch (InvalidDataException) { checks++; }
Check(OptiScalerInstaller.Uninstall(new InstallPlan { TargetDir=target,SettingsFolder=Path.Combine(data,"saved-settings") },log).Success,"Uninstall fixture");
Check(File.ReadAllText(Path.Combine(target,"save.dat")) == "keep my save","Save untouched");
Check(!File.Exists(Path.Combine(target,CommunityFsr4.DllName)),"Uninstall removes active community override");

var communityIni = IniFile.Parse("[FSR]\nFsr4GpuSupport=auto\nFsr4Model=3\nFsr4DoNotLoadAmdxc64=false\n");
var communityValues = OptiScalerOptions.ForIni(CommunityFsr4.Settings(communityIni, true), communityIni);
Check(communityValues.Any(s => s.Key == "Fsr4Model" && s.Value == "auto"), "DLL variant resets standard model selection");
Check(communityValues.Any(s => s.Key == "Fsr4GpuSupport" && s.Value == "2"), "DLL variant enables INT8 on nightly shape");
Check(communityValues.Any(s => s.Key == "Fsr4DoNotLoadAmdxc64" && s.Value == "true"), "DLL variant avoids driver provider");
Check(CommunityFsr4.Settings(communityIni, false).Single().Value is null, "Restoring stock puts driver provider choice back");
Check(!CommunityFsr4.Settings(IniFile.Parse("[FSR]\nFsr4ForceEnableInt8=auto\nFsr4Update=auto"),true).Any(s => s.Key == "Fsr4DoNotLoadAmdxc64"), "Old builds do not invent driver switch");
Check(model.ExpectedRuntimeVersion == "4.1.2-exact-r2-cyboman", "Community runtime version differs from Windows file version");

var nestedSource = Path.Combine(root,"nested-source");
Fixture("nested-source/OptiScaler.dll");
Fixture("nested-source/OptiScaler/amd_fidelityfx_upscaler_dx12.dll");
File.WriteAllText(Path.Combine(nestedSource,"OptiScaler.ini"),"[FSR]\nUpscalerIndex=auto\nFsr4GpuSupport=auto\nFsr4Model=3\nFsr4DoNotLoadAmdxc64=false\n[Upscalers]\nDx12Upscaler=auto\n");
var nested = Path.Combine(root,"nested-game");
Check(OptiScalerInstaller.Install(new InstallPlan { TargetDir=nested,SourceDir=nestedSource,ProxyName="dxgi.dll",GameId="nested" },log).Success,"Install nested DLL layout fixture");
var nestedManifest=OptiScalerInstaller.ReadManifest(nested)!;
var nestedGame=new GameInfo {TargetDir=nested,InstallDir=nested,Api=GraphicsApi.D3D12};
var managed=OptiScalerOptions.FsrUpscalerPath(nestedManifest)!;
Check(managed == Path.Combine("OptiScaler",CommunityFsr4.DllName),"Community checks recorded nested DLL");
Fixture("nested-game/amd_fidelityfx_upscaler_dx12.dll");
File.Copy(typeof(IniFile).Assembly.Location,Path.Combine(nested,managed),true);
Check(CommunityFsr4.WhyNot(nestedGame,null,nestedManifest) is not null,"Loose compatible root DLL must not mask incompatible managed DLL");
File.Copy(Path.Combine(nestedSource,managed),Path.Combine(nested,managed),true);
Check(CommunityFsr4.OriginalVersion(nested,nestedManifest) == "4.1.1.2740","Show actual managed original DLL version");

// Optional real user-supplied archive. Never download it, load its DLL, or include it in a release.
var archiveArg=Array.IndexOf(args,"--community-archive");
if(archiveArg >= 0)
{
    var files=await CommunityFsr4.ImportAsync(data,args[archiveArg+1]);
    Check(files.Count == 4,"Real pinned 7z imports all four models");
    Check(CommunityFsr4.Files(data).Count == 4,"Imported metadata survives reopening model library");
    foreach(var file in files)
    {
        Check(CommunityFsr4.Validate(file,data) is null,"Real model hash matches imported metadata " + file.Variant);
        var values=OptiScalerOptions.Upscalers(null,GraphicsApi.D3D12,CatalogLoader.LoadBuiltIn().Fsr4,true).First(u => u.Id == "fsr4").Settings
            .Concat(CommunityFsr4.Settings(communityIni,true)).ToList();
        var applied=OptiScalerInstaller.Configure(new InstallPlan { TargetDir=nested,IniSettings=values,OverrideFrom=file.Path,OverrideAs=managed,
            OverrideKind=file.Kind,RemoveOverride=CommunityFsr4.InUse(OptiScalerInstaller.ReadManifest(nested)!)?.Path },log);
        Check(applied.Success,"Apply real community model to nested fixture " + file.Variant + ": " + applied.Message);
        Check(OptiScalerInstaller.Sha256(Path.Combine(nested,managed)) == file.Sha256,"Applied DLL hash " + file.Variant);
        Check(OptiScalerInstaller.Verify(nested).Count == 0,"Applied real model verifies " + file.Variant);
        Check(CommunityFsr4.OriginalVersion(nested,OptiScalerInstaller.ReadManifest(nested)!) == "4.1.1.2740","Compatibility uses backup while override active " + file.Variant);
    }
    Check(OptiScalerInstaller.Configure(new InstallPlan {TargetDir=nested,RemoveOverride=managed,IniSettings=CommunityFsr4.Settings(communityIni,false)},log).Success,"Restore after all real model variants");
    Check(OptiScalerInstaller.Sha256(Path.Combine(nested,managed)) == OptiScalerInstaller.Sha256(Path.Combine(nestedSource,managed)),"Real model fixture restoration exact");
    Check(IniFile.Load(Path.Combine(nested,"OptiScaler.ini")).Get("FSR","Fsr4DoNotLoadAmdxc64") == "false","Restoration keeps original driver preference");
    var uiData=Path.GetFullPath(Path.Combine(".scratch","ui-data"));
    await CommunityFsr4.ImportAsync(uiData,args[archiveArg+1]);
    Check(CommunityFsr4.Files(uiData).Count == 4,"Real import remains visible in isolated UI library");
}

// Separate providers: simulated loader unless an existing official cache is explicitly supplied. Never execute either DLL.
var providerSource = Path.Combine(root, "provider-source");
var officialArg = Array.IndexOf(args, "--optiscaler-source");
if (officialArg >= 0)
{
    var official = Path.GetFullPath(args[officialArg + 1]);
    Directory.CreateDirectory(Path.Combine(providerSource, "OptiScaler"));
    foreach (var relative in new[] { "OptiScaler.dll", "OptiScaler.ini", Path.Combine("OptiScaler", CommunityFsr4.DllName) })
        File.Copy(Path.Combine(official, relative), Path.Combine(providerSource, relative));
}
else
{
    var proxyFixture = Fixture("provider-source/OptiScaler.dll");
    File.AppendAllText(proxyFixture, "Can't load custom upscaler %s\0Loaded custom {} from {}\0", Encoding.ASCII);
    Directory.CreateDirectory(Path.Combine(providerSource, "OptiScaler"));
    File.Copy(typeof(IniFile).Assembly.Location, Path.Combine(providerSource, "OptiScaler", CommunityFsr4.DllName));
    File.WriteAllText(Path.Combine(providerSource, "OptiScaler.ini"), "[Upscalers]\nDx12Upscaler=auto\n[FSR]\nUpscalerIndex=auto\nFsr4GpuSupport=auto\nFsr4Model=auto\nFsr4DoNotLoadAmdxc64=auto\n[Libraries]\nOptiDllPath=auto\nFfxDx12Path=auto\nFfxDx12SRPath=auto\n");
}
var providerTarget = Path.Combine(root, "provider-game");
Directory.CreateDirectory(providerTarget);
Check(OptiScalerInstaller.Install(new InstallPlan {TargetDir=providerTarget,SourceDir=providerSource,ProxyName="dxgi.dll",Version="provider-test",GameId="provider"}, log).Success,"Install modern provider fixture");
var providerExe = Fixture("provider-game/FsrModelLab.exe");
using (var stream = new FileStream(providerExe, FileMode.Append)) stream.Write(Encoding.ASCII.GetBytes("d3d12.dll\0"));
var providerGame = GameAnalyzer.Analyze(new DiscoveredGame("Cyboman Provider Lab", providerTarget, GameSourceKind.Manual), CancellationToken.None);
var providerIniPath = Path.Combine(providerTarget,"OptiScaler.ini");
InstallManifest ProviderManifest() => OptiScalerInstaller.ReadManifest(providerTarget)!;
IniFile ProviderIni() => IniFile.Load(providerIniPath);
InstallResult ApplyProvider(CommunityFsr4File? file) => OptiScalerInstaller.Configure(CommunityFsr4.CreatePlan(providerGame,null,ProviderManifest(),ProviderIni(),file,data),log);
Check(CommunityFsr4.SupportsCustomProvider(providerTarget,ProviderManifest(),ProviderIni()),"Detect custom FFX loader without executing it");
Check(CommunityFsr4.OriginalVersion(providerTarget,ProviderManifest()) != "4.1.1.2740","Modern stock DLL deliberately fails legacy version rule");
Check(CommunityFsr4.WhyNot(providerGame,null,ProviderManifest()) is null,"Separate provider accepts a modern incompatible-for-replacement stock DLL");
Check(!CommunityFsr4.SupportsCustomProvider(nested,nestedManifest,IniFile.Load(Path.Combine(nested,"OptiScaler.ini"))),"Old proxy never gains custom support from a version tag");
var providerRelative=CommunityFsr4.ProviderPath(providerTarget,ProviderIni())!;
Check(providerRelative == Path.Combine("OptiScaler","custom","Cyboman","ffx",CommunityFsr4.DllName),"Resolve actual OptiDllPath default");
Check(CommunityFsr4.IsProviderPath(providerRelative) && !CommunityFsr4.IsProviderPath("..\\"+providerRelative),"Provider allowlist blocks traversal");
Check(CommunityFsr4.ProviderPath(providerTarget,IniFile.Parse("[Libraries]\nOptiDllPath=..\\outside")) is null,"Refuse custom root outside game");
Check(CommunityFsr4.ProviderPath(providerTarget,IniFile.Parse("[Libraries]\nOptiDllPath=alternate")) == Path.Combine("alternate","custom","Cyboman","ffx",CommunityFsr4.DllName),"Honor explicit relative DLL root");
var noSubdir=Path.Combine(root,"provider-root-layout");
Directory.CreateDirectory(noSubdir);
Check(CommunityFsr4.ProviderPath(noSubdir,IniFile.Parse("[Libraries]\nOptiDllPath=auto")) == Path.Combine("custom","Cyboman","ffx",CommunityFsr4.DllName),"Honor root-only DLL layout");
var providerLive=Path.Combine(providerTarget,providerRelative);
Directory.CreateDirectory(Path.GetDirectoryName(providerLive)!);
File.WriteAllText(providerLive,"someone else's provider");
Check(CommunityFsr4.WhyNot(providerGame,null,ProviderManifest()) is not null,"Never adopt or overwrite an unrecorded custom provider");
File.Delete(providerLive);
var priorSettings = new List<IniSetting> {new("Upscalers","Dx12Upscaler","xess"),new("FSR","UpscalerIndex","1"),new("FSR","Fsr4Model","3"),new("FSR","Fsr4GpuSupport","0"),new("FSR","Fsr4DoNotLoadAmdxc64","false")};
Check(OptiScalerInstaller.Configure(new InstallPlan {TargetDir=providerTarget,IniSettings=priorSettings},log).Success,"Set prior per-game choices");
var untouchedStock=Path.Combine(providerTarget,"OptiScaler",CommunityFsr4.DllName);
var untouchedStockHash=OptiScalerInstaller.Sha256(untouchedStock);
var untouchedProxyHash=OptiScalerInstaller.Sha256(Path.Combine(providerTarget,"dxgi.dll"));
var providerModels=CommunityFsr4.Files(data).ToList();
if(providerModels.Count == 0)
    foreach(var variant in CommunityFsr4.Variants)
    {
        var file=Fixture("data/user-files/community-fsr4/fixture/"+variant+"/"+CommunityFsr4.DllName);
        File.AppendAllText(file,variant);
        providerModels.Add(new("rx6000",variant,file,OptiScalerInstaller.Sha256(file),"fixture"));
    }
foreach(var file in providerModels)
{
    // Deny writes/deletion of the stock DLL throughout every apply, proving it isn't the destination.
    using(var lockedStock=File.Open(untouchedStock,FileMode.Open,FileAccess.Read,FileShare.Read))
    {
        var result=ApplyProvider(file);
        Check(result.Success,"Apply separate provider "+file.Variant+": "+result.Message);
    }
    Check(ProviderManifest().CommunityFsr4?.Kind == file.Kind && ProviderManifest().Overrides is null,"Persist custom variant without a file override "+file.Variant);
    Check(OptiScalerInstaller.Sha256(providerLive)==file.Sha256,"Separate DLL hash "+file.Variant);
    Check(OptiScalerInstaller.Sha256(untouchedStock)==untouchedStockHash && OptiScalerInstaller.Sha256(Path.Combine(providerTarget,"dxgi.dll"))==untouchedProxyHash,"Bundled DLL and new OptiScaler binary unchanged "+file.Variant);
    Check(ProviderIni().Get("Upscalers","Dx12Upscaler")=="Cyboman" && ProviderIni().Get("Cyboman","UpscalerIndex")=="0","Select provider and its own version index "+file.Variant);
    Check(ProviderIni().Get("FSR","UpscalerIndex")=="1","Global SDK version choice stays independent "+file.Variant);
    Check(OptiScalerInstaller.Verify(providerTarget).Count==0,"Separate provider Verify "+file.Variant);
}
var iniBeforeFailure=File.ReadAllText(providerIniPath);
var kindBeforeFailure=ProviderManifest().CommunityFsr4!.Kind;
using(var heldProvider=File.Open(providerLive,FileMode.Open,FileAccess.Read,FileShare.Read))
    Check(!ApplyProvider(providerModels[0]).Success,"Locked provider refuses variant switch");
Check(File.ReadAllText(providerIniPath)==iniBeforeFailure && ProviderManifest().CommunityFsr4!.Kind==kindBeforeFailure,"Failed switch restores settings and selection");
var updateProvider=OptiScalerInstaller.Update(new InstallPlan {TargetDir=providerTarget,SourceDir=providerSource,Version="provider-next",ComponentId="optiscaler"},log);
Check(updateProvider.Success,"Update without old cache preserves separate provider: "+updateProvider.Message);
Check(File.Exists(providerLive) && ProviderManifest().CommunityFsr4?.Kind==kindBeforeFailure && ProviderIni().Get("Cyboman","UpscalerIndex")=="0","Update retains imported DLL, manifest and custom index");
Check(OptiScalerInstaller.UndoUpdate(new InstallPlan {TargetDir=providerTarget},log).Success,"Undo update restores active provider");
Check(ProviderManifest().CommunityFsr4?.Kind==kindBeforeFailure && OptiScalerInstaller.Verify(providerTarget).Count==0,"Undo provider state verifies");
Check(!OptiScalerInstaller.Update(new InstallPlan {TargetDir=providerTarget,SourceDir=source,Version="old-without-loader"},log).Success,"Incompatible build switch refuses before changing an active provider");
File.Delete(providerIniPath);
Check(OptiScalerInstaller.Repair(new InstallPlan {TargetDir=providerTarget,SourceDir=providerSource,Version="provider-test"},log).Success,"Repair missing ini while provider active");
Check(ProviderIni().Get("Upscalers","Dx12Upscaler")=="Cyboman" && ProviderIni().Get("Cyboman","UpscalerIndex")=="0","Ini repair preserves provider selection");
File.Delete(providerLive);
Check(OptiScalerInstaller.Verify(providerTarget).Count>0,"Missing provider is visible to Verify");
Check(OptiScalerInstaller.Repair(new InstallPlan {TargetDir=providerTarget,SourceDir=providerSource,Version="provider-test"},log).Success,"Repair keeps a missing user provider's ownership record");
Check(ApplyProvider(providerModels[0]).Success,"Reapply recovers missing provider from imported library");
Check(ApplyProvider(null).Success,"Turn off separate provider");
Check(ProviderManifest().CommunityFsr4 is null && !File.Exists(providerLive) && !ProviderIni().Has("Cyboman","UpscalerIndex"),"Off removes provider, selection and added index");
Check(priorSettings.All(s=>ProviderIni().Get(s.Section,s.Key)==s.Value),"Off restores every pre-activation choice after variants, update, undo and repair");
Check(OptiScalerInstaller.Sha256(untouchedStock)==untouchedStockHash,"Stock DLL untouched after entire lifecycle");
Check(ApplyProvider(providerModels[0]).Success,"Activate for HelixSR transition");
Check(OptiScalerInstaller.Configure(new InstallPlan {TargetDir=providerTarget,IniSettings=HelixSr.Settings(Path.Combine(data,"helixsr"))},log).Success,"Choose HelixSR through ordinary configure");
Check(ProviderManifest().CommunityFsr4 is null && !File.Exists(providerLive) && ProviderIni().Get("FSR","Fsr4DoNotLoadAmdxc64")=="false","HelixSR selection removes provider and restores driver preference");
Check(ApplyProvider(providerModels[0]).Success && ProviderIni().Get("Libraries","FfxDx12SRPath")=="auto","Cyboman activation clears HelixSR library redirect");
Check(ApplyProvider(null).Success && ProviderIni().Get("Libraries","FfxDx12SRPath")!.Contains("helixsr",StringComparison.OrdinalIgnoreCase),"Off restores prior HelixSR paths");
Check(OptiScalerInstaller.Configure(new InstallPlan {TargetDir=providerTarget,IniSettings=priorSettings.Concat(new[]{new IniSetting("Libraries","FfxDx12Path","auto"),new IniSetting("Libraries","FfxDx12SRPath","auto")}).ToList()},log).Success,"Return UI fixture to normal previous upscaler");
Check(ApplyProvider(providerModels[0]).Success,"Activate for tamper protection");
var safeProviderBytes=File.ReadAllBytes(providerLive);
File.AppendAllText(providerLive,"external change");
Check(!ApplyProvider(null).Success && ProviderManifest().CommunityFsr4 is not null,"Changed provider is not silently deleted");
File.WriteAllBytes(providerLive,safeProviderBytes);
Check(ApplyProvider(null).Success,"Restore unmodified provider after tamper check");
// Simulate a local.3 override retained across a later OptiScaler update, then migrate its backed-up stock file.
var legacyApply=OptiScalerInstaller.Configure(new InstallPlan {TargetDir=providerTarget,OverrideFrom=providerModels[0].Path,
    OverrideAs=Path.Combine("OptiScaler",CommunityFsr4.DllName),OverrideKind=providerModels[0].Kind,
    IniSettings=CommunityFsr4.Settings(ProviderIni(),true)},log);
Check(legacyApply.Success && CommunityFsr4.InUse(ProviderManifest()) is {UsesCustomProvider:false},"Read legacy community override without schema migration");
Check(ApplyProvider(providerModels[1]).Success && ProviderManifest().Overrides is null && ProviderManifest().CommunityFsr4 is not null,"Migrate legacy override and separate provider in one configure transaction");
Check(OptiScalerInstaller.Sha256(untouchedStock)==untouchedStockHash,"Migration restores legacy backup instead of leaving a modified stock DLL");
Check(ApplyProvider(null).Success,"Migrated provider can be turned off");
Check(OptiScalerInstaller.Configure(new InstallPlan {TargetDir=providerTarget,IniSettings=priorSettings},log).Success,"Leave modern UI fixture on a normal upscaler");
var uninstallTarget=Path.Combine(root,"provider-uninstall");
Directory.CreateDirectory(uninstallTarget);
Check(OptiScalerInstaller.Install(new InstallPlan {TargetDir=uninstallTarget,SourceDir=providerSource,ProxyName="dxgi.dll"},log).Success,"Install provider uninstall fixture");
var uninstallGame=new GameInfo {TargetDir=uninstallTarget,InstallDir=uninstallTarget,Api=GraphicsApi.D3D12};
File.WriteAllText(Path.Combine(uninstallTarget,"save.dat"),"keep");
Check(OptiScalerInstaller.Configure(CommunityFsr4.CreatePlan(uninstallGame,null,OptiScalerInstaller.ReadManifest(uninstallTarget)!,IniFile.Load(Path.Combine(uninstallTarget,"OptiScaler.ini")),providerModels[0],data),log).Success,"Activate provider before uninstall");
var uninstallProvider=Path.Combine(uninstallTarget,OptiScalerInstaller.ReadManifest(uninstallTarget)!.CommunityFsr4!.Path);
var otherProvider=Path.Combine(uninstallTarget,"OptiScaler","custom","UserProvider","ffx","keep.txt");
Directory.CreateDirectory(Path.GetDirectoryName(otherProvider)!);
File.WriteAllText(otherProvider,"user's independent provider");
Check(OptiScalerInstaller.Uninstall(new InstallPlan {TargetDir=uninstallTarget},log).Success && !File.Exists(uninstallProvider),"Uninstall removes separate provider through file manifest");
Check(File.ReadAllText(Path.Combine(uninstallTarget,"save.dat"))=="keep","Provider uninstall preserves unrelated game files");
Check(File.ReadAllText(otherProvider)=="user's independent provider","Provider uninstall preserves an independently installed custom provider");

var settings = new SettingsStore(data);
settings.Current.Language="zh-CN";
settings.Current.Window = new WindowPlacement { X=-1200,Y=50,Width=1000,Height=700,Maximized=true };
settings.Save(settings.Current);
var loaded = new SettingsStore(data).Current;
Check(loaded.Window is { X:-1200,Width:1000,Maximized:true },"Window placement round-trip");
L.Configure("zh-CN");
Check(L.T("Settings") == "设置","Chinese resource");
Check(L.ById(L.Id("Library")) == "游戏库","XAML resource ID");
Check(L.F($"Imported {4} community FSR models.") == "已导入 4 个社区 FSR 模型。","Chinese format arguments");
L.Configure("en-US");
Check(L.T("Settings") == "Settings","English fallback");
Check(AppLocations.PackageId == "UpscalerManager.App", "Independent install identity");
Check(Path.GetFileName(DataMigration.NewDataDir) == "UpscalerManager", "Independent data directory");
Check(DataMigration.Run() == DataMigration.NewDataDir, "Fork startup does not migrate upstream data");
Check(!AppIdentity.ApplicationUpdatesEnabled, "Upstream application updates disabled");
Check(Upshift.Core.Services.Shortcuts.ShortcutName == "Upscaler Manager.lnk", "Independent shortcut name");
Check(L.T("Remove Upshift from all games") == "Remove Upscaler Manager from all games", "English display branding");
Check(L.T("Independent local customization of Upshift by PCVGS. Not an official Upshift release.").Contains("Upshift by PCVGS"), "Preserve upstream attribution");
L.Configure("zh-CN");
Check(L.T("Restart Upshift").Contains("Upscaler Manager"), "Translated display branding");
Console.WriteLine($"PASS: {checks} regression checks. Fixtures: {Path.GetRelativePath(Environment.CurrentDirectory,root)}");
