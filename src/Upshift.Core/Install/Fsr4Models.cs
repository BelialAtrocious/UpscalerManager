using Upshift.Core.Hardware;
using Upshift.Core.Models;

namespace Upshift.Core.Install;

public enum Fsr4ModelChoice { Auto, Fp8, Int8, Int8Rdna2, Lite }

/// <summary>Exact model values from OptiScaler's own ini, as exposed in Upshift 1.6.
/// The choice belongs to one game; hardware/backend requirements are explained in the UI.</summary>
public static class Fsr4Models
{
    public const string Section = "FSR", Key = "Fsr4Model";
    public const string Auto = "auto", Fp8 = "0", Int8 = "1", Int8Rdna2 = "2", Int8Lite = "3";
    public const string NeedsNewerText = "Needs a newer OptiScaler";
    public const string Hint = "Saved for this game only. Requires FSR 4.1.1 or newer. FP8 needs RDNA 4; INT8 RDNA 2 and INT8 Lite require AMD's Vulkan driver FSR backend. Auto lets OptiScaler choose for your card.";

    public static string Label(Fsr4ModelChoice choice) => choice switch
    {
        Fsr4ModelChoice.Fp8 => "FP8",
        Fsr4ModelChoice.Int8 => "INT8",
        Fsr4ModelChoice.Int8Rdna2 => "INT8 RDNA 2",
        Fsr4ModelChoice.Lite => "INT8 Lite",
        _ => "Auto (recommended)"
    };

    public static string ShortName(Fsr4ModelChoice choice) => Label(choice);

    public static bool IsUpscaler(IniFile ini, GraphicsApi api) =>
        ini.Get("Upscalers", OptiScalerOptions.UpscalerKey(api))?.Trim().ToLowerInvariant() is "fsr31" or "fsr31_12"
        && ini.Get("FSR", "UpscalerIndex")?.Trim() == "0";

    public static bool Supported(IniFile ini) => ini.Has(Section, Key);

    public static IReadOnlyList<Fsr4ModelChoice> Offered(GpuInfo? gpu, GraphicsApi api, IniFile? ini) =>
        Enum.GetValues<Fsr4ModelChoice>();

    public static string? Value(Fsr4ModelChoice choice, GpuInfo? gpu, GraphicsApi api, IniFile? ini) => choice switch
    {
        Fsr4ModelChoice.Auto => Auto,
        Fsr4ModelChoice.Fp8 => Fp8,
        Fsr4ModelChoice.Int8 => Int8,
        Fsr4ModelChoice.Int8Rdna2 => Int8Rdna2,
        Fsr4ModelChoice.Lite => Int8Lite,
        _ => null
    };

    public static Fsr4ModelChoice? Current(IniFile ini) => !Supported(ini) ? null : ini.Get(Section, Key)?.Trim().ToLowerInvariant() switch
    {
        null or "" or Auto => Fsr4ModelChoice.Auto,
        Fp8 => Fsr4ModelChoice.Fp8,
        Int8 => Fsr4ModelChoice.Int8,
        Int8Rdna2 => Fsr4ModelChoice.Int8Rdna2,
        Int8Lite => Fsr4ModelChoice.Lite,
        _ => null
    };

    // Auto explicitly writes "auto": putting back a value from before Upshift's edit could re-enable another model.
    public static List<IniSetting> Settings(string value) => new() { new(Section, Key, value) };
}
