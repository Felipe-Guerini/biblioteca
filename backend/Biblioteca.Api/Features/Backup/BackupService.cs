using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Backup;

/// <summary>Cópias do banco: uma por dia, na pasta escolhida, e a volta a partir delas.</summary>
public sealed partial class BackupService(AppPaths paths, TimeProvider clock)
{
    public const string Failed = "Não foi possível fazer a cópia. Confira se o pendrive está conectado.";
    private const int Kept = 30;

    private sealed record Settings(string? BackupFolder);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Lock _gate = new();

    [GeneratedRegex(@"^biblioteca-\d{4}-\d{2}-\d{2}\.db$")]
    private static partial Regex DailyName();

    public string? Warning { get; private set; }

    private string DefaultFolder => Path.Combine(paths.DataDir, "copias");

    public string Folder
    {
        get
        {
            try
            {
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(paths.SettingsFile), Json)?.BackupFolder
                       ?? DefaultFolder;
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                return DefaultFolder;
            }
        }
    }

    private DateTime Now => clock.GetLocalNow().DateTime;
    private string TodayName => $"biblioteca-{Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.db";

    /// <summary>Cópias diárias, da mais nova para a mais antiga.</summary>
    public string[] Files()
    {
        try
        {
            return Directory.GetFiles(Folder).Select(Path.GetFileName).Where(n => DailyName().IsMatch(n!))
                .OrderDescending(StringComparer.Ordinal).ToArray()!;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public string? LastBackupOn => Files().FirstOrDefault()?.Substring("biblioteca-".Length, 10);

    /// <summary>Faz a cópia de hoje. Sem <paramref name="overwrite"/>, não repete a do dia.</summary>
    public bool Copy(bool overwrite)
    {
        lock (_gate)
        {
            if (!overwrite && Files().Contains(TodayName)) { Warning = null; return true; }
            if (!CopyTo(TodayName)) return false;

            foreach (var old in Files().Skip(Kept)) TryDelete(Path.Combine(Folder, old));
            return true;
        }
    }

    /// <summary>Cópia extra, com data e hora, antes de uma operação que troca os dados.</summary>
    public bool CopyBefore(string what)
    {
        lock (_gate)
            return CopyTo($"antes-de-{what}-{Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}.db");
    }

    private bool CopyTo(string name)
    {
        var folder = Folder;
        var temp = Path.Combine(folder, name + ".tmp");
        try
        {
            // A pasta padrão é criada; a escolhida não, para um pendrive ausente virar aviso.
            if (folder == DefaultFolder) Directory.CreateDirectory(folder);
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);

            using (var source = Open(paths.DatabaseFile, SqliteOpenMode.ReadWrite))
            using (var target = Open(temp, SqliteOpenMode.ReadWriteCreate))
                source.BackupDatabase(target);

            // Só troca o nome no fim: uma cópia interrompida nunca substitui uma boa.
            File.Move(temp, Path.Combine(folder, name), overwrite: true);
            Warning = null;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            TryDelete(temp);
            Warning = Failed;
            ErrorLog.Write(paths, e);
            return false;
        }
    }

    public bool SetFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || folder.Length > 260 || !Path.IsPathFullyQualified(folder.Trim()))
            return false;
        try
        {
            var full = Path.GetFullPath(folder.Trim());
            Directory.CreateDirectory(full);
            File.WriteAllText(paths.SettingsFile, JsonSerializer.Serialize(new Settings(full), Json));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Volta os dados de uma cópia diária. Devolve a frase do problema, ou null.</summary>
    public string? Restore(string? fileName, AppDbContext db)
    {
        const string Invalid = "Esse arquivo não é uma cópia da biblioteca.";
        lock (_gate)
        {
            // Só aceita um nome que esteja na lista: nada de caminhos escritos à mão.
            if (fileName is null || !Files().Contains(fileName)) return Invalid;
            var file = Path.Combine(Folder, fileName);

            try
            {
                using var source = Open(file, SqliteOpenMode.ReadOnly);
                if (!IsLibrary(source, db.Database.GetMigrations().ToHashSet())) return Invalid;
                if (!CopyBefore("restaurar")) return Failed;

                using var target = Open(paths.DatabaseFile, SqliteOpenMode.ReadWrite);
                source.BackupDatabase(target);
            }
            catch (SqliteException e)
            {
                ErrorLog.Write(paths, e);
                return Invalid;
            }

            db.Database.Migrate();
            return null;
        }
    }

    /// <summary>Confere se é um banco íntegro deste sistema, sem comandos escondidos.</summary>
    private static bool IsLibrary(SqliteConnection db, HashSet<string> known)
    {
        List<string> Read(string sql)
        {
            using var command = db.CreateCommand();
            command.CommandText = sql;
            using var reader = command.ExecuteReader();
            var values = new List<string>();
            while (reader.Read()) values.Add(reader.GetString(0));
            return values;
        }

        if (Read("PRAGMA quick_check") is not ["ok"]) return false;
        if (Read("SELECT name FROM sqlite_master WHERE type IN ('trigger','view')").Count > 0) return false;
        var tables = Read("SELECT name FROM sqlite_master WHERE type = 'table'");
        if (!new[] { "__EFMigrationsHistory", "AspNetUsers", "Books" }.All(tables.Contains)) return false;
        return Read("SELECT MigrationId FROM __EFMigrationsHistory").All(known.Contains);
    }

    private static SqliteConnection Open(string file, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Se o computador ficar ligado vários dias, a cópia continua sendo feita.</summary>
public sealed class DailyBackup(BackupService backup, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stop)) backup.Copy(overwrite: false);
        }
        catch (OperationCanceledException)
        {
            // O sistema está fechando.
        }
    }
}
