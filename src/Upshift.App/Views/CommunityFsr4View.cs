using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Upshift.App.Helpers;
using Upshift.Core.Install;
using Upshift.Core.UserFiles;
using Windows.Storage.Pickers;

namespace Upshift.App.Views;

public sealed partial class OptiScalerOptionsView
{
    private FrameworkElement CommunityFsr4Section(ViewModels.GameCardViewModel card, InstallManifest manifest)
    {
        var active = CommunityFsr4.InUse(manifest);
        var why = CommunityFsr4.WhyNot(card.Info, AppServices.EffectiveGpu, manifest);
        var models = CommunityFsr4.Files(AppServices.DataDir);
        var recommended = CommunityFsr4.RecommendedArchive(AppServices.EffectiveGpu);
        var ini = IniFile.Load(Path.Combine(card.Info.TargetDir!, "OptiScaler.ini"));
        var custom = CommunityFsr4.SupportsCustomProvider(card.Info.TargetDir!, manifest, ini);
        var box = new ComboBox { Header = L.T("Community FSR 4 model"), MinWidth = 280, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(box, L.T("Community FSR 4 model"));
        AutomationProperties.SetAutomationId(box, "CommunityFsr4ModelBox");
        box.Items.Add(new ComboBoxItem { Content = L.T("Off (restore previous upscaler)"), Tag = "stock" });
        foreach (var model in models.OrderBy(m => m.Archive == recommended ? 0 : 1).ThenBy(m => m.Variant))
            box.Items.Add(new ComboBoxItem { Content = model.Label, Tag = model.Kind });
        if (active is not null && !models.Any(m => m.Kind == active.Kind)) box.Items.Add(new ComboBoxItem { Content = active.Kind[CommunityFsr4.KindPrefix.Length..], Tag = active.Kind });
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == active?.Kind) ?? box.Items[0];

        var apply = new Button { Content = L.T("Apply community model to this game"), IsEnabled = false };
        AutomationProperties.SetName(apply, L.T("Apply community model to this game"));
        AutomationProperties.SetAutomationId(apply, "CommunityFsr4ApplyButton");
        var resultText = new TextBlock { TextWrapping = TextWrapping.Wrap };
        void RefreshChoice()
        {
            var choice = (box.SelectedItem as ComboBoxItem)?.Tag as string;
            var stock = choice == "stock";
            apply.Content = L.T(stock ? "Turn off Cyboman and restore settings" : "Apply community model to this game");
            AutomationProperties.SetName(apply, (string)apply.Content);
            apply.IsEnabled = AppServices.PretendGpu is null && Library is not null
                && (stock ? active is not null : why is null && (choice != active?.Kind || !CommunityFsr4.IsSelected(ini, manifest)
                    || !CommunityFsr4.ConfiguredFileMatches(card.Info.TargetDir!, manifest)) && models.Any(m => m.Kind == choice));
        }
        box.SelectionChanged += (_, _) => RefreshChoice();
        RefreshChoice();
        apply.Click += async (_, _) =>
        {
            if (_building || Library is null || AppServices.PretendGpu is not null || box.SelectedItem is not ComboBoxItem { Tag: string choice }) return;
            var model = models.FirstOrDefault(m => m.Kind == choice);
            // Re-read the record and blockers at click time: the user may have changed the game while this view was open.
            var latest = OptiScalerInstaller.ReadManifest(card.Info.TargetDir!);
            if (latest is null || latest.Removed) { Build(); return; }
            if (choice != "stock" && (CommunityFsr4.WhyNot(card.Info, AppServices.EffectiveGpu, latest)
                ?? (model is null ? "Import the community FSR archive first." : CommunityFsr4.Validate(model, AppServices.DataDir))) is { } problem)
            { resultText.Text = L.T(problem); return; }
            box.IsEnabled = apply.IsEnabled = false;
            try
            {
                var result = await Library.ConfigureCommunityFsr4Async(card, model);
                if (result is null || !result.Success)
                {
                    resultText.Text = result is null ? L.T("The setting wasn't saved") : L.T(result.Message);
                    // Configure can rebuild the page before returning, detaching the old result text.
                    await Notice(L.T("Community FSR 4"), resultText.Text);
                    return;
                }
                await Notice(L.T("Community FSR 4"), model is null ? L.T("Cyboman is off and the previous upscaler settings were restored. Restart the game.")
                    : L.F($"Applied {model.Label} to this game. Restart the game, then check the FSR version in OptiScaler's overlay: {model.ExpectedRuntimeVersion}."));
                Build();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { resultText.Text = L.T(ScreenText.Clean(ex.Message)); }
            finally { box.IsEnabled = true; RefreshChoice(); }
        };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock { Text = L.T("Community FSR 4"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        body.Children.Add(new InfoBar
        {
            IsOpen = true, IsClosable = false, Severity = why is null ? InfoBarSeverity.Informational : InfoBarSeverity.Warning,
            Title = active is null ? L.T("Not applied to this game") : L.T("Community model configured for this game"),
            Message = active is null ? L.T(custom
                ? "Choose Exact or Lossy and press Apply. Cyboman loads as a separate upscaler; OptiScaler's bundled FSR DLL stays unchanged. No older OptiScaler is needed."
                : "This build uses legacy DLL replacement. A current OptiScaler test build can load Cyboman separately.")
                : active.Kind[CommunityFsr4.KindPrefix.Length..] + " · " + L.T("Restart the game. This records the selected file; it does not confirm the running game's renderer.")
        });
        if (why is not null) body.Children.Add(new TextBlock { Text = L.T(why), TextWrapping = TextWrapping.Wrap });
        if (custom && CommunityFsr4.ProviderPath(card.Info.TargetDir!, ini) is { } providerPath)
            body.Children.Add(new TextBlock { Text = L.F($"Separate provider: {providerPath}. OptiScaler's bundled FSR version: {CommunityFsr4.OriginalVersion(card.Info.TargetDir!, manifest) ?? "?"}."), TextWrapping = TextWrapping.Wrap });
        else if (OptiScalerOptions.FsrUpscalerPath(manifest) is { } dll)
            body.Children.Add(new TextBlock { Text = L.F($"Managed DLL: {dll} · original version: {CommunityFsr4.OriginalVersion(card.Info.TargetDir!, manifest) ?? "?"}. Required: 4.1.1.2740."), TextWrapping = TextWrapping.Wrap });
        body.Children.Add(box);
        body.Children.Add(apply);
        body.Children.Add(resultText);
        body.Children.Add(new TextBlock
        {
            Text = L.T("Exact keeps AMD's full model output. Lossy trades some image accuracy for speed. Lite uses AMD's smaller network. Restart the game after changing the file."),
            TextWrapping = TextWrapping.Wrap, FontSize = 12
        });
        body.Children.Add(new TextBlock
        {
            Text = L.T("On supported builds, OptiScaler's upscaler is shown as Cyboman. Check its FSR version for a name ending in -cyboman; the standard FSR model menu is separate. RDR2 must run in DX12 mode."),
            TextWrapping = TextWrapping.Wrap, FontSize = 12
        });
        body.Children.Add(CommunityFsr4ImportControl(() => Build()));
        return body;
    }

    internal static FrameworkElement CommunityFsr4ImportControl(Action? changed = null)
    {
        var inventory = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        AutomationProperties.SetAutomationId(inventory, "CommunityFsr4Inventory");
        void RefreshInventory()
        {
            var files = CommunityFsr4.Files(AppServices.DataDir);
            inventory.Text = files.Count == 0 ? L.T("No community models imported yet.")
                : L.F($"Imported models: {files.Count}. These are available locally; apply one on each game's Upscaling page.")
                    + "\n" + string.Join("\n", files.OrderBy(m => m.Archive).ThenBy(m => m.Variant).Select(m => "• " + m.Label));
        }
        RefreshInventory();
        var status = new InfoBar { IsClosable = false, IsOpen = false };
        var import = new Button { Content = L.T("Import Cyboman archive…") };
        AutomationProperties.SetName(import, L.T("Import Cyboman archive…"));
        import.Click += async (_, _) =>
        {
            import.IsEnabled = false;
            try
            {
                var picker = new FileOpenPicker();
                picker.FileTypeFilter.Add(".7z");
                picker.FileTypeFilter.Add(".zip");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainAppWindow!));
                var file = await picker.PickSingleFileAsync();
                if (file is null) return;
                status.Severity = InfoBarSeverity.Informational;
                status.Message = L.T("Verifying and importing the community archive…");
                status.IsOpen = true;
                var models = await CommunityFsr4.ImportAsync(AppServices.DataDir, file.Path);
                RefreshInventory();
                // Show a dialog before rebuilding a game's view, so success cannot disappear with the old control.
                var message = L.F($"Imported {models.Count} community FSR models.") + "\n\n"
                    + L.T("Importing only adds models to your library. Choose a model on the game's Upscaling page and press Apply. No game files were changed by this import.");
                status.Message = message;
                var notice = new ContentDialog { Title = L.T("Community FSR 4"), Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    CloseButtonText = L.T("Close"), XamlRoot = import.XamlRoot };
                await notice.ShowAsync();
                changed?.Invoke();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            { status.Severity = InfoBarSeverity.Error; status.Message = L.T(ScreenText.Clean(ex.Message)); status.IsOpen = true; }
            finally { import.IsEnabled = true; }
        };
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new HyperlinkButton { Content = L.T("Get community FSR 4 from the author"), NavigateUri = new Uri(CommunityFsr4.ReleaseUrl), Padding = new Thickness(0) },
                new TextBlock { Text = L.T("Import the original dll-2026-11-22 .7z or .zip for your GPU. All four models are verified and kept locally. RX 9000 is not supported."), TextWrapping = TextWrapping.Wrap, FontSize = 12 },
                inventory, import, status
            }
        };
    }
}
