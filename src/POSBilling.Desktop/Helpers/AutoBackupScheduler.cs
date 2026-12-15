using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using POSBilling.Business.Interfaces;
using POSBilling.Common.Helpers;
using Serilog;

namespace POSBilling.Desktop.Helpers;

/// <summary>
/// Background scheduler that manages automated system backups on startup and at scheduled daily times.
/// </summary>
public static class AutoBackupScheduler
{
    private static IServiceProvider? _serviceProvider;
    private static System.Threading.Timer? _scheduleTimer;
    private static bool _isBackingUp = false;
    private static bool _startupBackupCompleted = false;

    /// <summary>
    /// Initializes the automatic backup scheduler with the application service provider.
    /// </summary>
    public static void Initialize(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;

        // Perform Startup backup asynchronously in background with a brief 2-second grace period
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(2000);
                await PerformStartupBackupAsync();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed in background startup backup worker.");
            }
        });

        // Initialize background timer checking every 30 seconds
        _scheduleTimer?.Dispose();
        _scheduleTimer = new System.Threading.Timer(OnTimerTick, null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));
    }

    private static void OnTimerTick(object? state)
    {
        _ = CheckAndRunScheduledBackupAsync();
    }

    /// <summary>
    /// Performs an automatic backup on application startup if enabled in settings.
    /// </summary>
    public static async Task PerformStartupBackupAsync()
    {
        if (_startupBackupCompleted || _serviceProvider == null) return;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var settingService = scope.ServiceProvider.GetRequiredService<ISettingService>();

            var startupSetting = await settingService.GetValueAsync("AutoBackupOnStartup");
            bool enableStartup = startupSetting == null || startupSetting.Equals("true", StringComparison.OrdinalIgnoreCase);

            if (!enableStartup) return;

            await PerformBackupCoreAsync("Startup");
            _startupBackupCompleted = true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to perform automatic startup backup.");
        }
    }

    /// <summary>
    /// Checks the scheduled backup time and runs the backup if current time is reached and not yet executed today.
    /// </summary>
    public static async Task CheckAndRunScheduledBackupAsync()
    {
        if (_isBackingUp || _serviceProvider == null) return;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var settingService = scope.ServiceProvider.GetRequiredService<ISettingService>();

            var scheduledSetting = await settingService.GetValueAsync("AutoBackupScheduled");
            bool isScheduledEnabled = scheduledSetting == null || scheduledSetting.Equals("true", StringComparison.OrdinalIgnoreCase);
            if (!isScheduledEnabled) return;

            var timeSetting = await settingService.GetValueAsync("AutoBackupTime") ?? "17:00"; // default: 5:00 PM
            if (!TryParseScheduledTime(timeSetting, out var scheduledTime))
            {
                scheduledTime = new TimeSpan(17, 0, 0); // 5 PM fallback
            }

            var now = DateTime.Now;
            var currentTimeOfDay = now.TimeOfDay;

            // Trigger if system time has reached or passed the scheduled time
            if (currentTimeOfDay >= scheduledTime)
            {
                var lastBackupDateStr = await settingService.GetValueAsync("LastScheduledBackupDate");
                string todayStr = now.ToString("yyyy-MM-dd");

                if (string.IsNullOrWhiteSpace(lastBackupDateStr) || lastBackupDateStr != todayStr)
                {
                    _isBackingUp = true;
                    try
                    {
                        await PerformBackupCoreAsync("Daily");
                        await settingService.SetValueAsync("LastScheduledBackupDate", todayStr);
                        Log.Information("Daily scheduled backup completed successfully at {Time}", now);
                    }
                    finally
                    {
                        _isBackingUp = false;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error while evaluating auto backup schedule.");
        }
    }

    /// <summary>
    /// Core backup execution helper.
    /// </summary>
    public static async Task PerformBackupCoreAsync(string backupType)
    {
        if (_serviceProvider == null) return;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var settingService = scope.ServiceProvider.GetRequiredService<ISettingService>();

            string? customBackupDir = await settingService.GetValueAsync("AutoBackupDirectory");
            var retentionSetting = await settingService.GetValueAsync("AutoBackupRetentionDays");
            int retentionDays = int.TryParse(retentionSetting, out int days) && days > 0 ? days : 7;

            var dbFullPath = AppPathHelper.GetDatabasePath();
            if (!File.Exists(dbFullPath)) return;

            var targetFolder = backupType.Equals("Manual", StringComparison.OrdinalIgnoreCase)
                ? AppPathHelper.GetManualBackupDirectory(customBackupDir)
                : AppPathHelper.GetDailyBackupDirectory(customBackupDir);

            if (!Directory.Exists(targetFolder))
            {
                Directory.CreateDirectory(targetFolder);
            }

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string backupFileName = $"WWM-POS_{backupType}_{timestamp}.posbak";
            string backupFilePath = Path.Combine(targetFolder, backupFileName);

            AppPathHelper.CreateFullBackup(backupFilePath);

            // Cleanup backups older than retention policy
            var rootBackupDir = !string.IsNullOrWhiteSpace(customBackupDir) ? customBackupDir : AppPathHelper.GetDefaultBackupDirectory();
            AppPathHelper.CleanupOldBackups(rootBackupDir, retentionDays);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error performing {BackupType} backup.", backupType);
            throw;
        }
    }

    /// <summary>
    /// Safely parses time strings like "17:00", "05:00 PM", "5:00 PM", etc.
    /// </summary>
    public static bool TryParseScheduledTime(string? raw, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        raw = raw.Trim();

        if (TimeSpan.TryParse(raw, out result)) return true;

        if (DateTime.TryParse(raw, out var dt))
        {
            result = dt.TimeOfDay;
            return true;
        }

        return false;
    }
}
