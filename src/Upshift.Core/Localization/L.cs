using System.Globalization;
using System.Text.Json;

namespace Upshift.Core.Localization;

/// <summary>UI-only translations; configuration values, paths and game names never pass through this service.</summary>
public static class L
{
    private static readonly Dictionary<string, string> Chinese = Load();
    private static readonly Dictionary<string, string> OriginalsById = Chinese.Keys.ToDictionary(Id, StringComparer.Ordinal);
    public static string Language { get; private set; } = "system";
    public static bool IsChinese => Language == "zh-CN" || Language == "system" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";

    public static void Configure(string? language) => Language = language is "zh-CN" or "en-US" ? language : "system";
    public static string T(string text) => Services.AppIdentity.DisplayText(IsChinese && Chinese.TryGetValue(text, out var translation) ? translation : text);
    public static string F(FormattableString text) => string.Format(CultureInfo.CurrentCulture, T(text.Format), text.GetArguments());

    public static string ById(string id)
    {
        return OriginalsById.TryGetValue(id, out var original) ? T(original) : id;
    }

    public static string Id(string text) => "s" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..12];

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(L).Assembly.GetManifestResourceStream("zh-CN.json");
        return stream is null ? new(StringComparer.Ordinal) : JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new(StringComparer.Ordinal);
    }
}
