using POSBilling.Business;
using POSBilling.Data.Seed;
using POSBilling.Data.Context;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace POSBilling.Desktop;

internal static class Program
{
    public static IServiceProvider ServiceProvider { get; private set; } = null!;

    [STAThread]
    static void Main()
    {
        // Configure Serilog with secure AppData logs folder
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(POSBilling.Common.Helpers.AppPathHelper.GetLogPath(), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        ApplicationConfiguration.Initialize();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) =>
        {
            Log.Error(e.Exception, "Unhandled UI Thread Exception");
            MessageBox.Show($"Application Error: {e.Exception.Message}\n\nStack Trace:\n{e.Exception.StackTrace}", "HS fitness & sports — Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };

        // Load persisted session preferences (Remember Me) and saved theme mode
        POSBilling.Desktop.Helpers.SessionManager.LoadSavedSettings();
        POSBilling.Desktop.Helpers.AppTheme.LoadSavedTheme();

        try
        {
            using var splash = new Forms.Splash.SplashScreenForm();
            splash.Show();
            splash.Refresh();

            var initTask = Task.Run(async () =>
            {
                splash.UpdateStatus(15, "Initializing Core Engine...");
                // Build DI container with robust resolved database path
                var services = new ServiceCollection();
                var dbFullPath = POSBilling.Common.Helpers.AppPathHelper.GetDatabasePath();
                var connectionString = $"Data Source={dbFullPath}";

                services.AddDrMusaServices(connectionString);
                ServiceProvider = services.BuildServiceProvider();

                splash.UpdateStatus(45, "Configuring database & automated backup...");
                // Initialize Automatic & Scheduled Backup Scheduler
                try
                {
                    POSBilling.Desktop.Helpers.AutoBackupScheduler.Initialize(ServiceProvider);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to initialize automatic backup scheduler.");
                }

                splash.UpdateStatus(70, "Verifying database integrity...");
                // Run migrations & seed & database self-healing
                using (var scope = ServiceProvider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<POSBillingDbContext>();
                    await DbSeeder.SeedAsync(db);

                    try
                    {
                        await POSBilling.Business.Services.DatabaseRepairService.RepairHistoricalCorruptedCostsAsync(db);
                        await POSBilling.Business.Services.DatabaseRepairService.RepairPaymentSynchronizationAsync(db);
                    }
                    catch (Exception repairEx)
                    {
                        Log.Warning(repairEx, "Historical data integrity repair encountered a warning during startup.");
                    }
                }

                splash.UpdateStatus(95, "Loading security & terminal modules...");
                await Task.Delay(250);

                splash.UpdateStatus(100, "Ready!");
                await Task.Delay(200);
            });

            var startTime = DateTime.UtcNow;
            while (!initTask.IsCompleted || (DateTime.UtcNow - startTime).TotalMilliseconds < 1800)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(15);
            }

            if (initTask.IsFaulted)
            {
                throw initTask.Exception?.InnerException ?? new Exception("Startup initialization failed.");
            }

            splash.Close();

            // Launch Login form
            Application.Run(new Forms.Login.LoginForm(ServiceProvider));
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application failed to start.");
            MessageBox.Show($"Startup error: {ex.Message}", "HS fitness & sports — Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}