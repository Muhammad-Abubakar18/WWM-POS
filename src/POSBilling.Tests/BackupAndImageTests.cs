using System;
using System.IO;
using POSBilling.Common.Helpers;
using Xunit;

namespace POSBilling.Tests;

public class BackupAndImageTests
{
    [Fact]
    public void ResolveProductImagePath_WithNullOrEmpty_ReturnsNull()
    {
        Assert.Null(AppPathHelper.ResolveProductImagePath(null));
        Assert.Null(AppPathHelper.ResolveProductImagePath(""));
        Assert.Null(AppPathHelper.ResolveProductImagePath("   "));
    }

    [Fact]
    public void ResolveProductImagePath_WithExistingFileInProductImages_ResolvesCorrectly()
    {
        var imagesDir = AppPathHelper.GetProductImagesDirectory();
        var testFileName = $"test_image_{Guid.NewGuid():N}.jpg";
        var fullPath = Path.Combine(imagesDir, testFileName);

        try
        {
            File.WriteAllText(fullPath, "dummy image content");

            var resolved = AppPathHelper.ResolveProductImagePath(testFileName);
            Assert.NotNull(resolved);
            Assert.Equal(fullPath, resolved);
        }
        finally
        {
            if (File.Exists(fullPath))
            {
                try { File.Delete(fullPath); } catch { }
            }
        }
    }

    [Fact]
    public void CreateAndRestoreFullBackup_CreatesValidArchiveAndRestores()
    {
        var tempFolder = Path.Combine(Path.GetTempPath(), $"POS_Test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempFolder);

        var backupZipPath = Path.Combine(tempFolder, "test_backup.posbak");

        try
        {
            // Ensure DB exists
            var dbPath = AppPathHelper.GetDatabasePath();
            if (!File.Exists(dbPath))
            {
                var dir = Path.GetDirectoryName(dbPath)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(dbPath, "test db content");
            }

            // Create a test product image
            var imagesDir = AppPathHelper.GetProductImagesDirectory();
            var testImageFile = Path.Combine(imagesDir, $"backup_test_{Guid.NewGuid():N}.jpg");
            File.WriteAllText(testImageFile, "test image bytes");

            // Backup
            AppPathHelper.CreateFullBackup(backupZipPath);
            Assert.True(File.Exists(backupZipPath));
            Assert.True(new FileInfo(backupZipPath).Length > 0);

            // Restore test
            AppPathHelper.RestoreFullBackup(backupZipPath);
            Assert.True(File.Exists(dbPath));
            Assert.True(File.Exists(testImageFile));

            // Cleanup test image
            try { File.Delete(testImageFile); } catch { }
        }
        finally
        {
            try { Directory.Delete(tempFolder, true); } catch { }
        }
    }

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public BackupAndImageTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void InspectBackupProducts()
    {
        var dbPath = AppPathHelper.GetDatabasePath();
        _output.WriteLine($"Active DB Path: {dbPath}");
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Products";
            var count = Convert.ToInt32(cmd.ExecuteScalar());
            _output.WriteLine($"Active DB Products count: {count}");

            cmd.CommandText = "SELECT Id, Name, CurrentStock, ImagePath FROM Products LIMIT 10";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                _output.WriteLine($" - Prod ID={r["Id"]}: {r["Name"]}, Stock={r["CurrentStock"]}, Image={r["ImagePath"]}");
            }
            conn.Close();
        }

        // Also check posbak in G drive if available
        var gDriveBackup = @"G:\My Drive\POS-Data-Backup\Manual\ZS-POS_1000_Products.posbak";
        if (File.Exists(gDriveBackup))
        {
            var tempDir = Path.Combine(Path.GetTempPath(), $"Inspect_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                System.IO.Compression.ZipFile.ExtractToDirectory(gDriveBackup, tempDir, true);
                var extractedDb = Path.Combine(tempDir, "POSBilling.db");
                if (File.Exists(extractedDb))
                {
                    using var conn2 = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={extractedDb}");
                    conn2.Open();
                    using var cmd2 = conn2.CreateCommand();
                    cmd2.CommandText = "SELECT COUNT(*) FROM Products";
                    var count2 = Convert.ToInt32(cmd2.ExecuteScalar());
                    _output.WriteLine($"POSBAK Archive DB Products count: {count2}");
                    conn2.Close();
                }
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }

    [Fact]
    public void RestoreGDriveBackupToActiveDb()
    {
        var gDriveBackup = @"G:\My Drive\POS-Data-Backup\Manual\ZS-POS_1000_Products.posbak";
        if (File.Exists(gDriveBackup))
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            AppPathHelper.RestoreFullBackup(gDriveBackup);

            var dbPath = AppPathHelper.GetDatabasePath();
            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Products";
            var count = Convert.ToInt32(cmd.ExecuteScalar());
            conn.Close();

            _output.WriteLine($"Active DB Products count after restore: {count}");
            Assert.True(count >= 1000, $"Expected >= 1000 products after restore, got {count}");
        }
    }
}
