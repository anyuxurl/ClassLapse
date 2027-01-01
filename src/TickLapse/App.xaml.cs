using System.Runtime.Versioning;
using System.Windows;
using TickLapse.Core;
using TickLapse.Views;

namespace TickLapse;

[SupportedOSPlatform("windows")]
public partial class App : Application
{
    private TrayApp? _trayApp;
    private ProcessWatchdog? _watchdog;
    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private Mutex? _legacyInstanceMutex;
    private bool _ownsLegacyInstanceMutex;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (ProcessWatchdog.IsInvocation(e.Args))
        {
            int exitCode = await ProcessWatchdog.RunAsync(e.Args);
            Shutdown(exitCode);
            return;
        }

        if (e.Args.Length > 0 && e.Args[0].StartsWith("--"))
        {
            int exitCode = await DevCli.RunAsync(e.Args);
            Shutdown(exitCode);
            return;
        }

        if (!TryAcquireSingleInstance())
        {
            Log.Info("another TickLapse instance is already running; exiting");
            Shutdown(0);
            return;
        }

        foreach (string error in LegacyBrandMigration.CopyApplicationData())
            Log.Warn("legacy application data migration: " + error);
        Log.Info($"TickLapse starting (PID {Environment.ProcessId})");
        _watchdog = ProcessWatchdog.TryStartForCurrentProcess();

        var configStore = new ConfigStore();
        configStore.MigrateOnDiskIfNeeded();
        var cameraService = new CameraService();
        var config = configStore.Load();
        if (!string.Equals(configStore.FilePath, ConfigStore.DefaultConfigPath, StringComparison.OrdinalIgnoreCase))
            Log.Warn("continuing with the original configuration because its migration has not completed");

        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exePath))
                AutoStartManager.MigrateLegacyEntry(exePath, config.AutoStartWithWindows);
        }
        catch (Exception ex)
        {
            Log.Warn("legacy auto-start migration failed; original entry retained: " + ex.Message);
        }

        if (NeedsFirstRunSetup(config))
        {
            Log.Info("first-run setup required (missing camera or output folder)");
            var wizard = new SettingsWindow(configStore, cameraService, isFirstRun: true);
            var completed = wizard.ShowDialog();
            if (completed != true)
            {
                Log.Info("first-run cancelled by user, exiting");
                Shutdown(0);
                return;
            }
        }

        var scheduler = new CaptureScheduler(configStore);
        _trayApp = new TrayApp(configStore, cameraService, scheduler);
        _trayApp.Start();
        Log.Info("scheduler started, tray ready");
    }

    private static bool NeedsFirstRunSetup(Models.AppConfig config)
    {
        return string.IsNullOrWhiteSpace(config.Camera.DeviceMoniker)
            || string.IsNullOrWhiteSpace(config.Storage.OutputFolder);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _watchdog?.MarkCleanExit();
        Log.Info("TickLapse exiting");
        _trayApp?.Dispose();
        if (_ownsSingleInstanceMutex)
        {
            try { _singleInstanceMutex?.ReleaseMutex(); }
            catch (ApplicationException) { /* already released */ }
        }
        _singleInstanceMutex?.Dispose();
        if (_ownsLegacyInstanceMutex)
        {
            try { _legacyInstanceMutex?.ReleaseMutex(); }
            catch (ApplicationException) { /* already released */ }
        }
        _legacyInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private bool TryAcquireSingleInstance()
    {
        try
        {
            // Claim the compatibility mutex as well, so an earlier installed executable cannot
            // run alongside TickLapse and contend for the same camera or output directory.
            _legacyInstanceMutex = new Mutex(
                initiallyOwned: true,
                name: LegacyBrandMigration.LegacySingleInstanceMutexName,
                createdNew: out bool legacyCreatedNew);
            _ownsLegacyInstanceMutex = legacyCreatedNew;
            if (!legacyCreatedNew) return false;

            _singleInstanceMutex = new Mutex(
                initiallyOwned: true,
                name: @"Local\TickLapse.SingleInstance",
                createdNew: out bool createdNew);
            _ownsSingleInstanceMutex = createdNew;
            return createdNew;
        }
        catch (Exception ex)
        {
            Log.Warn("single-instance guard unavailable: " + ex.Message);
            return true;
        }
    }
}
