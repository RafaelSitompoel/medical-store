using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using MedicalStore.App.ViewModels;
using MedicalStore.App.Views;
using MedicalStore.Core;
using MedicalStore.LocalApi;
using Microsoft.Extensions.DependencyInjection;

namespace MedicalStore.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = new ServiceCollection()
                .AddSingleton<AppPaths>()
                .AddSingleton<StoreRepository>()
                .AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                .AddSingleton<CatalogSync>()
                .AddSingleton<Updater>()
                .AddSingleton<Connectivity>()
                .AddSingleton<LocalApiHost>()
                .AddSingleton<AdminService>()
                .AddSingleton<DrugReference>()
                .AddSingleton<SyncService>()
                .AddSingleton<AdminViewModel>()
                .AddSingleton<MainViewModel>()
                .BuildServiceProvider();
            var paths = services.GetRequiredService<AppPaths>();
            try
            {
                paths.EnsureWritable();
                var vm = services.GetRequiredService<MainViewModel>();
                var window = new MainWindow { DataContext = vm };
                desktop.MainWindow = window;
                vm.Shutdown = () => desktop.Shutdown();
                AdminWindow? admin = null;
                vm.OpenAdmin = () =>
                {
                    if (admin is null)
                    {
                        admin = new AdminWindow { DataContext = services.GetRequiredService<AdminViewModel>() };
                        admin.Closed += async (_, _) => { admin = null; await vm.LoadAsync(); };
                    }
                    admin.Show();
                    admin.Activate();
                };
                Dispatcher.UIThread.UnhandledException += (_, e) =>
                {
                    paths.Log("ERROR " + e.Exception);
                    vm.Message = "Terjadi kesalahan: " + e.Exception.Message;
                    e.Handled = true;
                };
                window.Opened += async (_, _) =>
                {
                    var ok = await vm.LoadAsync();
                    if (ok) ok = await vm.StartServicesAsync();
                    // --ui-check: buka semua halaman lalu keluar (dipakai uji otomatis)
                    if (desktop.Args?.Contains("--ui-check") == true)
                    {
                        var shots = Directory.CreateDirectory(Path.Combine(paths.Root, "shots")).FullName;
                        void Snapshot(Window w, string name)
                        {
                            using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(
                                new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height));
                            bitmap.Render(w);
                            bitmap.Save(Path.Combine(shots, name.Replace(" ", "-").Replace("&", "dan") + ".png"));
                        }
                        await vm.RefreshReferenceAsync();
                        for (var i = 0; i < 5; i++) { vm.Page = i; await Task.Delay(500); Snapshot(window, "toko-" + i); }
                        if (Environment.GetEnvironmentVariable("CI") == "true")
                        {
                            vm.OpenAdmin();
                            ok &= await services.GetRequiredService<AdminViewModel>().UiCheckAsync(name => Snapshot(admin!, name));
                        }
                        desktop.Shutdown(ok && vm.Products.Count > 0 ? 0 : 1);
                    }
                };
            }
            catch (StoreException e)
            {
                desktop.MainWindow = new Window
                {
                    Title = "Medical Store", Width = 520, Height = 280,
                    Content = new TextBlock { Text = e.Message, Margin = new Thickness(24), TextWrapping = TextWrapping.Wrap },
                };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
