using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MedicalStore.App.ViewModels;

namespace MedicalStore.App.Views;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType Db = new("Backup database") { Patterns = ["*.db"] };

    public MainWindow() => InitializeComponent();

    private async void OnBackup(object? sender, RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"medicalstore-{DateTime.Now:yyyyMMdd-HHmm}.db", FileTypeChoices = [Db],
        });
        if (file?.TryGetLocalPath() is { } path) await ((MainViewModel)DataContext!).BackupAsync(path);
    }

    private async void OnRestore(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Restore akan MENGGANTI data saat ini", FileTypeFilter = [Db],
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) await ((MainViewModel)DataContext!).RestoreAsync(path);
    }
}
