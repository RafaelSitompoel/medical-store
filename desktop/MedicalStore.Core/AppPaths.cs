namespace MedicalStore.Core;

/// <summary>Lokasi data sesuai standar tiap OS, terpisah dari folder program.</summary>
public class AppPaths
{
    public string Root { get; }
    public string Database => Path.Combine(Root, "medicalstore.db");
    public string Cache => Path.Combine(Root, "cache");
    public string Backups => Path.Combine(Root, "backups");
    public string ApiToken => Path.Combine(Root, "api-token.txt");
    public string LogFile => Path.Combine(Root, "logs", "app.log");

    public AppPaths(string? root = null) =>
        Root = root ?? (Environment.GetEnvironmentVariable("MEDICALSTORE_DATA") is { Length: > 0 } custom ? custom : DefaultRoot());

    private static string DefaultRoot()
    {
        // Windows: C:\ProgramData\MedicalStore
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MedicalStore");
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
            return Path.Combine(home, "Library", "Application Support", "MedicalStore");
        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        return Path.Combine(string.IsNullOrEmpty(xdg) ? Path.Combine(home, ".local", "share") : xdg, "MedicalStore");
    }

    public void EnsureWritable()
    {
        try
        {
            Directory.CreateDirectory(Cache);
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            var probe = Path.Combine(Root, $".write-test-{Environment.ProcessId}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            throw new StoreException($"Aplikasi tidak bisa menulis ke folder data:\n{Root}\n\n{e.Message}\n\nPeriksa izin folder atau pasang ulang aplikasi.");
        }
    }

    public void Log(string message)
    {
        try { File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}"); }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException) { Console.Error.WriteLine(message); }
    }
}
