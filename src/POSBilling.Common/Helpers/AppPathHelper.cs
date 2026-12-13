using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace POSBilling.Common.Helpers;

public static class AppPathHelper
{
    private static string? _cachedDbPath;

    /// <summary>
    /// Returns the absolute path to the SQLite database file.
    /// Handles both Development (local repo) and Production/Installed (%LOCALAPPDATA%).
    /// </summary>
    public static string GetDatabasePath()
    {
        if (_cachedDbPath != null) return _cachedDbPath;

        // 1. Check if running in development mode (root repository database folder exists)
        var devDbPath = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "database", "POSBilling.db"));
        if (File.Exists(devDbPath))
        {
            _cachedDbPath = devDbPath;
            return _cachedDbPath;
        }

        // 2. Production / Installed mode: Use %LOCALAPPDATA%\POSBilling\database\POSBilling.db
        var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "POSBilling", "database");
        if (!Directory.Exists(appDataDir))
        {
            Directory.CreateDirectory(appDataDir);
        }

        _cachedDbPath = Path.Combine(appDataDir, "POSBilling.db");

        // If an initial database is packaged alongside the executable, copy it over on first run
        var localSeedDb = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "database", "POSBilling.db");
        if (!File.Exists(_cachedDbPath) && File.Exists(localSeedDb))
        {
            try { File.Copy(localSeedDb, _cachedDbPath); } catch { }
        }

        return _cachedDbPath;
    }

    /// <summary>
    /// Returns the dedicated directory for storing imported product images (%LOCALAPPDATA%\POSBilling\ProductImages).
    /// </summary>
    public static string GetProductImagesDirectory()
    {
        var dbPath = GetDatabasePath();
        var imagesDir = Path.Combine(Path.GetDirectoryName(dbPath)!, "ProductImages");
        if (!Directory.Exists(imagesDir))
        {
            Directory.CreateDirectory(imagesDir);
        }
        return imagesDir;
    }

    /// <summary>
    /// Safely resolves a stored image path (relative filename, relative path, or legacy absolute path)
    /// to an existing absolute path on disk, or returns null if not found.
    /// </summary>
    public static string? ResolveProductImagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        var imagesDir = GetProductImagesDirectory();

        // 1. Direct filename or relative path inside ProductImages (e.g., "prod_12.jpg" or "ProductImages\prod_12.jpg")
        var filename = Path.GetFileName(path);
        var inInternalStorage = Path.Combine(imagesDir, filename);
        if (File.Exists(inInternalStorage))
        {
            return inInternalStorage;
        }

        // 2. Relative to base app or database folder
        if (!Path.IsPathRooted(path))
        {
            var relativeToDb = Path.Combine(Path.GetDirectoryName(GetDatabasePath())!, path);
            if (File.Exists(relativeToDb)) return relativeToDb;
        }

        // 3. Fallback to legacy absolute path if it still exists on disk
        if (File.Exists(path))
        {
            return path;
        }

        return null;
    }

    /// <summary>
    /// Returns the rolling log file path pattern in %LOCALAPPDATA%\POSBilling\logs
    /// </summary>
    public static string GetLogPath()
    {
        var logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "POSBilling", "logs");
        if (!Directory.Exists(logDir))
        {
            Directory.CreateDirectory(logDir);
        }
        return Path.Combine(logDir, "posbilling-.log");
    }

    /// <summary>
    /// Returns the root backup directory.
    /// </summary>
    public static string GetDefaultBackupDirectory()
    {
        var dbPath = GetDatabasePath();
        var backupDir = Path.Combine(Path.GetDirectoryName(dbPath)!, "backups");
        if (!Directory.Exists(backupDir))
        {
            Directory.CreateDirectory(backupDir);
        }
        return backupDir;
    }

    /// <summary>
    /// Returns the dedicated directory for daily automatic backups (backups\Daily).
    /// </summary>
    public static string GetDailyBackupDirectory(string? rootBackupDir = null)
    {
        var root = string.IsNullOrWhiteSpace(rootBackupDir) ? GetDefaultBackupDirectory() : rootBackupDir;
        var dailyDir = Path.Combine(root, "Daily");
        if (!Directory.Exists(dailyDir))
        {
            Directory.CreateDirectory(dailyDir);
        }
        return dailyDir;
    }

    /// <summary>
    /// Returns the dedicated directory for manual on-demand backups (backups\Manual).
    /// </summary>
    public static string GetManualBackupDirectory(string? rootBackupDir = null)
    {
        var root = string.IsNullOrWhiteSpace(rootBackupDir) ? GetDefaultBackupDirectory() : rootBackupDir;
        var manualDir = Path.Combine(root, "Manual");
        if (!Directory.Exists(manualDir))
        {
            Directory.CreateDirectory(manualDir);
        }
        return manualDir;
    }

    /// <summary>
    /// Returns the dedicated directory for saving receipt snapshots.
    /// </summary>
    public static string GetReceiptsDirectory()
    {
        var dbPath = GetDatabasePath();
        var receiptsDir = Path.Combine(Path.GetDirectoryName(dbPath)!, "receipts");
        if (!Directory.Exists(receiptsDir))
        {
            Directory.CreateDirectory(receiptsDir);
        }
        return receiptsDir;
    }

    /// <summary>
    /// Flushes and checkpoints any uncommitted WAL transactions directly into the main .db file.
    /// </summary>
    public static void CheckpointSqlite(string dbPath)
    {
        if (!File.Exists(dbPath)) return;
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE); PRAGMA optimize;";
            cmd.ExecuteNonQuery();
            conn.Close();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        catch { }
    }

    /// <summary>
    /// Creates a complete all-in-one backup archive (.posbak) containing both the database (checkpointed) and ProductImages folder.
    /// </summary>
    public static void CreateFullBackup(string targetFilePath)
    {
        var dbPath = GetDatabasePath();
        if (!File.Exists(dbPath))
            throw new FileNotFoundException("Database file not found for backup.");

        // Checkpoint WAL transactions into the main .db file first
        CheckpointSqlite(dbPath);

        var ext = Path.GetExtension(targetFilePath).ToLowerInvariant();
        if (ext == ".db")
        {
            File.Copy(dbPath, targetFilePath, overwrite: true);
            return;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), $"POS_Backup_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            File.Copy(dbPath, Path.Combine(tempDir, "POSBilling.db"), overwrite: true);

            var walFile = dbPath + "-wal";
            if (File.Exists(walFile))
            {
                try { File.Copy(walFile, Path.Combine(tempDir, "POSBilling.db-wal"), true); } catch { }
            }

            var shmFile = dbPath + "-shm";
            if (File.Exists(shmFile))
            {
                try { File.Copy(shmFile, Path.Combine(tempDir, "POSBilling.db-shm"), true); } catch { }
            }

            var imagesDir = GetProductImagesDirectory();
            if (Directory.Exists(imagesDir))
            {
                var targetImagesDir = Path.Combine(tempDir, "ProductImages");
                Directory.CreateDirectory(targetImagesDir);
                foreach (var img in Directory.GetFiles(imagesDir))
                {
                    try { File.Copy(img, Path.Combine(targetImagesDir, Path.GetFileName(img)), true); } catch { }
                }
            }

            if (File.Exists(targetFilePath))
            {
                File.Delete(targetFilePath);
            }

            ZipFile.CreateFromDirectory(tempDir, targetFilePath, CompressionLevel.Optimal, false);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    /// <summary>
    /// Restores a full backup archive (.posbak) or legacy .db file into active application storage.
    /// </summary>
    public static void RestoreFullBackup(string sourceFilePath)
    {
        if (!File.Exists(sourceFilePath))
            throw new FileNotFoundException("Backup file not found.", sourceFilePath);

        var dbPath = GetDatabasePath();
        var walPath = dbPath + "-wal";
        var shmPath = dbPath + "-shm";
        var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();

        // Release all SQLite locks on existing database
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (ext == ".db")
        {
            try { if (File.Exists(walPath)) File.Delete(walPath); } catch { }
            try { if (File.Exists(shmPath)) File.Delete(shmPath); } catch { }

            File.Copy(sourceFilePath, dbPath, overwrite: true);

            var sourceWal = sourceFilePath + "-wal";
            if (File.Exists(sourceWal))
            {
                try { File.Copy(sourceWal, walPath, overwrite: true); } catch { }
            }
            var sourceShm = sourceFilePath + "-shm";
            if (File.Exists(sourceShm))
            {
                try { File.Copy(sourceShm, shmPath, overwrite: true); } catch { }
            }

            CheckpointSqlite(dbPath);
            return;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), $"POS_Restore_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            ZipFile.ExtractToDirectory(sourceFilePath, tempDir, true);

            var dbSource = Path.Combine(tempDir, "POSBilling.db");
            if (!File.Exists(dbSource))
            {
                dbSource = Directory.GetFiles(tempDir, "*.db", SearchOption.AllDirectories).FirstOrDefault();
            }

            if (dbSource != null && File.Exists(dbSource))
            {
                // Delete active WAL/SHM files so stale WAL state doesn't overwrite restored DB
                try { if (File.Exists(walPath)) File.Delete(walPath); } catch { }
                try { if (File.Exists(shmPath)) File.Delete(shmPath); } catch { }

                File.Copy(dbSource, dbPath, overwrite: true);

                var dbDir = Path.GetDirectoryName(dbSource)!;
                var dbBaseName = Path.GetFileNameWithoutExtension(dbSource);
                var zipWal = Path.Combine(dbDir, dbBaseName + ".db-wal");
                if (File.Exists(zipWal))
                {
                    try { File.Copy(zipWal, walPath, overwrite: true); } catch { }
                }

                var zipShm = Path.Combine(dbDir, dbBaseName + ".db-shm");
                if (File.Exists(zipShm))
                {
                    try { File.Copy(zipShm, shmPath, overwrite: true); } catch { }
                }

                // Checkpoint the restored database so all transactions are fully merged
                CheckpointSqlite(dbPath);
            }

            var imagesSource = Path.Combine(tempDir, "ProductImages");
            if (!Directory.Exists(imagesSource))
            {
                var found = Directory.GetDirectories(tempDir, "ProductImages", SearchOption.AllDirectories).FirstOrDefault();
                if (found != null) imagesSource = found;
            }

            if (Directory.Exists(imagesSource))
            {
                var imagesTarget = GetProductImagesDirectory();
                foreach (var img in Directory.GetFiles(imagesSource))
                {
                    try { File.Copy(img, Path.Combine(imagesTarget, Path.GetFileName(img)), true); } catch { }
                }
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    /// <summary>
    /// Deletes backups older than the specified retention days (default: 7) and cleans up legacy files.
    /// </summary>
    public static void CleanupOldBackups(string directory, int daysToKeep = 7)
    {
        if (!Directory.Exists(directory)) return;

        try
        {
            var cutoff = DateTime.Now.AddDays(-daysToKeep);
            var patterns = new[] { "*.posbak", "*.db", "*.zip" };
            var files = patterns.SelectMany(p => Directory.GetFiles(directory, p, SearchOption.AllDirectories))
                .Select(f => new FileInfo(f));

            foreach (var file in files)
            {
                if (file.Name.StartsWith("DrMusa_", StringComparison.OrdinalIgnoreCase) || file.CreationTime < cutoff)
                {
                    try { file.Delete(); } catch { }
                }
            }
        }
        catch { }
    }
}
