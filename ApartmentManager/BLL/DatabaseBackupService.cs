using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ApartmentManager.DAL;
using ApartmentManager.Utilities;
using Microsoft.Data.SqlClient;
using Serilog;

namespace ApartmentManager.BLL;

public class BackupHistoryItem
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath.Replace('\\', '/'));
    public DateTime BackupDate { get; set; }
    public decimal SizeMB { get; set; }
    public string ExecutedBy { get; set; } = string.Empty;
    public string BackupType { get; set; } = "Full";
}

/// <summary>
/// Real SQL Server Backup & Restore service compatible with SQL Server on Docker (Linux) and Windows.
/// Strictly for Admin role.
/// </summary>
public static class DatabaseBackupService
{
    public static (bool IsLinux, string DatabaseName, string TargetDirectory) DetectServerBackupEnvironment()
    {
        using var connection = DatabaseHelper.CreateConnection();
        var builder = new SqlConnectionStringBuilder(connection.ConnectionString);
        string dbName = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "ApartmentManagerDB" : builder.InitialCatalog;

        connection.Open();
        bool isLinux = false;
        try
        {
            using var cmd = new SqlCommand("SELECT host_platform FROM sys.dm_os_host_info;", connection);
            string? platform = cmd.ExecuteScalar()?.ToString();
            isLinux = string.Equals(platform, "Linux", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            isLinux = false;
        }

        string configuredDockerPath = ConfigurationHelper.GetAppSetting("BackupDockerPath");
        string dir = isLinux
            ? (string.IsNullOrWhiteSpace(configuredDockerPath) ? "/var/opt/mssql/backup" : configuredDockerPath).TrimEnd('/')
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "backups"));

        return (isLinux, dbName, dir);
    }

    public static (bool Success, string Message, string FilePath, decimal SizeMB) BackupDatabase(int? executedByUserId, bool isAutoBackup = false)
    {
        string actionName = isAutoBackup ? "AutoBackupDatabase" : "BackupDatabase";
        string diskPath = string.Empty;

        try
        {
            var env = DetectServerBackupEnvironment();
            string safeDb = new string(env.DatabaseName.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray());
            string fileName = $"{safeDb}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";

            if (env.IsLinux)
            {
                diskPath = $"{env.TargetDirectory}/{fileName}";
            }
            else
            {
                Directory.CreateDirectory(env.TargetDirectory);
                diskPath = Path.Combine(env.TargetDirectory, fileName);
            }

            using var connection = DatabaseHelper.CreateConnection();
            connection.Open();

            // Ensure Linux backup folder exists if SQL Server has default backup dir fallback
            string backupSql = $"BACKUP DATABASE [{env.DatabaseName.Replace("]", "]]")}] TO DISK = @DiskPath WITH INIT, FORMAT, NAME = @BackupName;";
            try
            {
                using var cmd = new SqlCommand(backupSql, connection) { CommandTimeout = 180 };
                cmd.Parameters.AddWithValue("@DiskPath", diskPath);
                cmd.Parameters.AddWithValue("@BackupName", $"{env.DatabaseName} Full Backup {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                cmd.ExecuteNonQuery();
            }
            catch (SqlException sqlEx) when (env.IsLinux && sqlEx.Message.Contains("Operating system error", StringComparison.OrdinalIgnoreCase))
            {
                // Fallback to SQL Server default data directory (/var/opt/mssql/data) if /var/opt/mssql/backup is not mounted yet
                diskPath = $"/var/opt/mssql/data/{fileName}";
                using var retryCmd = new SqlCommand(backupSql, connection) { CommandTimeout = 180 };
                retryCmd.Parameters.AddWithValue("@DiskPath", diskPath);
                retryCmd.Parameters.AddWithValue("@BackupName", $"{env.DatabaseName} Full Backup {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                retryCmd.ExecuteNonQuery();
            }

            // Read actual backup size from msdb
            decimal sizeMb = QueryBackupSizeMb(connection, env.DatabaseName, diskPath);
            string nowIso = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            UpsertConfig(connection, "LastBackupAt", nowIso, "Thời điểm sao lưu gần nhất", executedByUserId);
            UpsertConfig(connection, "LastBackupFile", diskPath, "File sao lưu gần nhất", executedByUserId);

            string summary = $"Sao lưu thành công: {diskPath} ({sizeMb:N2} MB)";
            AuditLogDAL.LogAction(executedByUserId, actionName, "SystemConfig", description: summary);
            Log.Information("Database backup succeeded: {DiskPath} ({SizeMB} MB)", diskPath, sizeMb);

            return (true, summary, diskPath, sizeMb);
        }
        catch (Exception ex)
        {
            string err = $"Sao lưu thất bại ({diskPath}): {ex.Message}";
            AuditLogDAL.LogAction(executedByUserId, $"{actionName}_Failed", "SystemConfig", description: err);
            Log.Error(ex, "Database backup failed: {DiskPath}", diskPath);
            return (false, err, diskPath, 0);
        }
    }

    public static List<BackupHistoryItem> ListBackupHistory()
    {
        var list = new List<BackupHistoryItem>();

        try
        {
            using var connection = DatabaseHelper.CreateConnection();
            var builder = new SqlConnectionStringBuilder(connection.ConnectionString);
            string dbName = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "ApartmentManagerDB" : builder.InitialCatalog;

            const string sql = @"
SELECT TOP 25
    bmf.physical_device_name,
    bs.backup_finish_date,
    CAST(bs.backup_size / 1048576.0 AS DECIMAL(18,2)) AS SizeMB,
    ISNULL(bs.user_name, N'sa') AS UserName,
    CASE bs.type WHEN 'D' THEN N'Full' WHEN 'I' THEN N'Differential' ELSE N'Log' END AS BackupType
FROM msdb.dbo.backupset bs
INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
WHERE bs.database_name = @DbName
  AND bmf.physical_device_name IS NOT NULL
ORDER BY bs.backup_finish_date DESC;";

            connection.Open();
            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@DbName", dbName);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new BackupHistoryItem
                {
                    FilePath = reader.GetString(0),
                    BackupDate = reader.GetDateTime(1),
                    SizeMB = reader.GetDecimal(2),
                    ExecutedBy = reader.GetString(3),
                    BackupType = reader.GetString(4)
                });
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not query msdb backup history");
        }

        return list;
    }

    public static (bool Success, string Message) RestoreDatabase(string diskPath, int? executedByUserId)
    {
        if (string.IsNullOrWhiteSpace(diskPath))
        {
            return (false, "Vui lòng chọn file sao lưu (.bak) hợp lệ.");
        }

        var currentBuilder = new SqlConnectionStringBuilder(DatabaseHelper.GetConnectionString());
        string dbName = string.IsNullOrWhiteSpace(currentBuilder.InitialCatalog) ? "ApartmentManagerDB" : currentBuilder.InitialCatalog;
        string escapedDb = dbName.Replace("]", "]]");

        var masterBuilder = new SqlConnectionStringBuilder(currentBuilder.ConnectionString)
        {
            InitialCatalog = "master",
            Pooling = false
        };

        try
        {
            SqlConnection.ClearAllPools();
            using var masterConn = new SqlConnection(masterBuilder.ConnectionString);
            masterConn.Open();

            try
            {
                string singleUserSql = $"ALTER DATABASE [{escapedDb}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;";
                using (var cmd = new SqlCommand(singleUserSql, masterConn) { CommandTimeout = 60 })
                {
                    cmd.ExecuteNonQuery();
                }

                string restoreSql = $"RESTORE DATABASE [{escapedDb}] FROM DISK = @DiskPath WITH REPLACE;";
                using (var cmd = new SqlCommand(restoreSql, masterConn) { CommandTimeout = 240 })
                {
                    cmd.Parameters.AddWithValue("@DiskPath", diskPath);
                    cmd.ExecuteNonQuery();
                }
            }
            finally
            {
                try
                {
                    string multiUserSql = $"ALTER DATABASE [{escapedDb}] SET MULTI_USER;";
                    using var cmd = new SqlCommand(multiUserSql, masterConn) { CommandTimeout = 60 };
                    cmd.ExecuteNonQuery();
                }
                catch (Exception multiEx)
                {
                    Log.Warning(multiEx, "Failed restoring MULTI_USER state on {DbName}", dbName);
                }
            }

            SqlConnection.ClearAllPools();
            string msg = $"Khôi phục CSDL thành công từ {diskPath}.";
            AuditLogDAL.LogAction(executedByUserId, "RestoreDatabase", "SystemConfig", description: msg);
            Log.Information("Database restored from {DiskPath}", diskPath);
            return (true, msg);
        }
        catch (Exception ex)
        {
            string err = $"Khôi phục CSDL thất bại ({diskPath}): {ex.Message}";
            try
            {
                AuditLogDAL.LogAction(executedByUserId, "RestoreDatabase_Failed", "SystemConfig", description: err);
            }
            catch { }
            Log.Error(ex, "Database restore failed from {DiskPath}", diskPath);
            return (false, err);
        }
    }

    private static decimal QueryBackupSizeMb(SqlConnection connection, string dbName, string diskPath)
    {
        try
        {
            const string sql = @"
SELECT TOP 1 CAST(bs.backup_size / 1048576.0 AS DECIMAL(18,2))
FROM msdb.dbo.backupset bs
INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
WHERE bs.database_name = @DbName AND bmf.physical_device_name = @DiskPath
ORDER BY bs.backup_finish_date DESC;";
            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("@DbName", dbName);
            cmd.Parameters.AddWithValue("@DiskPath", diskPath);
            object? val = cmd.ExecuteScalar();
            if (val != null && val != DBNull.Value)
            {
                return Convert.ToDecimal(val);
            }
        }
        catch { }

        return 0m;
    }

    private static void UpsertConfig(SqlConnection connection, string key, string value, string description, int? userId)
    {
        const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.SystemConfig WHERE ConfigKey = @Key)
    UPDATE dbo.SystemConfig SET ConfigValue = @Value, UpdatedAt = GETDATE(), UpdatedBy = @UserId WHERE ConfigKey = @Key;
ELSE
    INSERT INTO dbo.SystemConfig (ConfigKey, ConfigValue, Description, UpdatedAt, UpdatedBy)
    VALUES (@Key, @Value, @Desc, GETDATE(), @UserId);";

        using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("@Key", key);
        cmd.Parameters.AddWithValue("@Value", value);
        cmd.Parameters.AddWithValue("@Desc", description);
        cmd.Parameters.AddWithValue("@UserId", userId.HasValue ? userId.Value : DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
