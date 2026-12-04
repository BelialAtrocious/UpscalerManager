using Microsoft.UI.Xaml.Markup;

namespace Upshift.App.Helpers;

[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed class Translate : MarkupExtension
{
    public string Key { get; set; } = "";
    protected override object ProvideValue() => Core.Localization.L.ById(Key);
}
