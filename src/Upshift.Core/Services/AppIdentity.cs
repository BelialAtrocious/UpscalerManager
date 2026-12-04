namespace Upshift.Core.Services;

/// <summary>Local fork identity. Keep the packaging script and app project metadata in sync.</summary>
public static class AppIdentity
{
    public const string Name = "Upscaler Manager";
    public const string PackageId = "UpscalerManager.App";
    public const string DataDirectoryName = "UpscalerManager";
    public const string ExecutableName = "UpscalerManager.exe";
    public const string IconName = "UpscalerManager.ico";
    public const string LogoName = "UpscalerManager.svg";
    public const string UpstreamUrl = "https://github.com/PCVGS-CA/Upshift";

    // This fork has no update feed. Never install an upstream Upshift package over this app.
    public static bool ApplicationUpdatesEnabled => false;

    /// <summary>Apply product branding after translation; resource keys and XAML IDs stay stable across upstream merges.</summary>
    public static string DisplayText(string text) => text.Contains("PCVGS", StringComparison.Ordinal)
        || text.Contains("upstream Upshift", StringComparison.OrdinalIgnoreCase)
        ? text : text.Replace("Upshift", Name, StringComparison.Ordinal);
}
