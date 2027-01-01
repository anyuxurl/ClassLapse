using System.IO;

namespace TickLapse.Core;

/// <summary>
/// Compatibility with installations released under the ClassLapse name.
/// Existing photos stay at the configured output path; old application data is never removed.
/// </summary>
public static class LegacyBrandMigration
{
    public const string LegacyName = "ClassLapse";
    public const string LegacySingleInstanceMutexName = @"Local\ClassLapse.SingleInstance";

    public static string DataDirectory(string? applicationDataRoot = null) => Path.Combine(
        applicationDataRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TickLapse");

    public static string LegacyDataDirectory(string? applicationDataRoot = null) => Path.Combine(
        applicationDataRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        LegacyName);

    /// <summary>
    /// Copy configuration, logs and capture history without replacing newer files.
    /// Each file is installed atomically, so an interrupted copy cannot create a partial config.
    /// Failure is reported to the caller and does not delete or change the original files.
    /// </summary>
    public static IReadOnlyList<string> CopyApplicationData(string? applicationDataRoot = null)
    {
        var errors = new List<string>();
        string source = LegacyDataDirectory(applicationDataRoot);
        string destination = DataDirectory(applicationDataRoot);
        if (!Directory.Exists(source)) return errors;

        CopyFile(Path.Combine(source, "config.json"), Path.Combine(destination, "config.json"));
        try
        {
            foreach (string backup in Directory.EnumerateFiles(source, "config.json.bak.*"))
                CopyFile(backup, Path.Combine(destination, Path.GetFileName(backup)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add("configuration backups: " + ex.Message);
        }

        CopyDirectory(Path.Combine(source, "logs"), Path.Combine(destination, "logs"));
        CopyDirectory(Path.Combine(source, "capture-journal"), Path.Combine(destination, "capture-journal"));
        return errors;

        void CopyDirectory(string from, string to)
        {
            if (!Directory.Exists(from)) return;
            try
            {
                foreach (string file in Directory.EnumerateFiles(from))
                    CopyFile(file, Path.Combine(to, Path.GetFileName(file)));
                foreach (string directory in Directory.EnumerateDirectories(from))
                    CopyDirectory(directory, Path.Combine(to, Path.GetFileName(directory)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(from + ": " + ex.Message);
            }
        }

        void CopyFile(string from, string to)
        {
            if (!File.Exists(from) || File.Exists(to)) return;
            string temporary = to + ".migration-" + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(from, temporary, overwrite: false);
                try { File.Move(temporary, to, overwrite: false); }
                catch (IOException) when (File.Exists(to)) { /* another writer installed the file */ }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(from + ": " + ex.Message);
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Keep using the original configuration when its copy could not be installed.</summary>
    public static string ResolveConfigPath(string? applicationDataRoot = null)
    {
        string current = Path.Combine(DataDirectory(applicationDataRoot), "config.json");
        if (File.Exists(current)) return current;
        string legacy = Path.Combine(LegacyDataDirectory(applicationDataRoot), "config.json");
        return File.Exists(legacy) ? legacy : current;
    }
}
