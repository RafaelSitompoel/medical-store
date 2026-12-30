using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using MedicalStore.App.ViewModels;

namespace MedicalStore.App.Views;

public partial class AdminWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(10) };

    public AdminWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            var vm = (AdminViewModel)DataContext!;
            vm.PickFile = Pick;
            await vm.ShowLogin();
            _timer.Tick += async (_, _) => await vm.PollAsync();
            _timer.Start();
        };
        Closed += async (_, _) => { _timer.Stop(); await ((AdminViewModel)DataContext!).ShowLogin(); };
    }

    private async Task<string?> Pick(bool save, string name)
    {
        var type = new FilePickerFileType(Path.GetExtension(name)) { Patterns = ["*" + Path.GetExtension(name)] };
        if (save)
            return (await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = name, FileTypeChoices = [type] }))?.TryGetLocalPath();
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [type] });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }
}
