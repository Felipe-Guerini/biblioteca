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
    private const string FutureDate = "Há cópias com data do futuro. Confira a data do computador.";
    private const string LostFolder = "Não deu para ler onde as cópias ficam. Escolha a pasta de novo.";
    private const int Kept = 30;
    private const int ExtraKept = 10;

    // Só as contas: não voltam no tempo junto com os dados.
    private static readonly string[] AccountTables =
        ["AspNetUsers", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserTokens"];

    private sealed record Settings(string? BackupFolder);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Lock _gate = new();
    private string? _warning;

    [GeneratedRegex(@"^biblioteca-\d{4}-\d{2}-\d{2}\.db$")]
    private static partial Regex DailyName();

    [GeneratedRegex(@"^antes-de-(restaurar|atualizar|redefinir)-\d{4}-\d{2}-\d{2}-\d{6}\.db$")]
    private static partial Regex ExtraName();

    public string? Warning => _warning ?? (ReadFolder().Broken ? LostFolder : null);

    private string DefaultFolder => Path.Combine(paths.DataDir, "copias");

    public string Folder => ReadFolder().Folder;

    private (string Folder, bool Broken) ReadFolder()
    {
        try
        {
            if (!File.Exists(paths.SettingsFile)) return (DefaultFolder, false);
            var chosen = JsonSerializer.Deserialize<Settings>(File.ReadAllText(paths.SettingsFile), Json)?.BackupFolder;
            return (chosen ?? DefaultFolder, chosen is null);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return (DefaultFolder, true);
        }
    }

    private DateTime Now => clock.GetLocalNow().DateTime;
    private string Stamp(string format) => Now.ToString(format, CultureInfo.InvariantCulture);
    private string TodayName => $"biblioteca-{Stamp("yyyy-MM-dd")}.db";

    /// <summary>Nomes da pasta que seguem o padrão, do mais novo para o mais antigo.</summary>
    private string[] Named(Regex pattern)
    {
        try
        {
            return Directory.GetFiles(Folder).Select(Path.GetFileName).Where(n => pattern.IsMatch(n!))
                // Pela data e hora do nome, sem contar o começo dele.
                .OrderByDescending(n => n![n!.IndexOf("-20", StringComparison.Ordinal)..], StringComparer.Ordinal)
                .ToArray()!;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Cópias diárias e, depois, as feitas antes de trocar os dados.</summary>
    public string[] Files() => [.. Named(DailyName()), .. Named(ExtraName())];

    public string? LastBackupOn => Named(DailyName()).FirstOrDefault()?.Substring("biblioteca-".Length, 10);

    /// <summary>Faz a cópia de hoje. Sem <paramref name="overwrite"/>, não repete a do dia.</summary>
    public bool Copy(bool overwrite)
    {
        lock (_gate)
        {
            var today = TodayName;
            if (!overwrite && Named(DailyName()).Contains(today)) { _warning = null; return true; }
            if (!CopyTo(Folder, today)) return false;

            // A de hoje nunca é apagada, mesmo com a data do computador errada.
            var others = Named(DailyName()).Where(n => n != today).ToArray();
            foreach (var old in others.Skip(Kept - 1)) TryDelete(Path.Combine(Folder, old));
            if (others.Any(n => string.CompareOrdinal(n, today) > 0)) _warning = FutureDate;
            return true;
        }
    }

    /// <summary>Cópia extra, com data e hora, antes de uma operação que troca os dados.</summary>
    public bool CopyBefore(string what)
    {
        lock (_gate)
        {
            var name = $"antes-de-{what}-{Stamp("yyyy-MM-dd-HHmmss")}.db";
            // Sem o pendrive, guarda no computador: melhor que ficar sem cópia.
            if (!CopyTo(Folder, name) && !CopyTo(DefaultFolder, name)) return false;
            foreach (var old in Named(ExtraName()).Skip(ExtraKept)) TryDelete(Path.Combine(Folder, old));
            return true;
        }
    }

    private bool CopyTo(string folder, string name)
    {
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
            _warning = null;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            TryDelete(temp);
            _warning = Failed;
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
            // Grava num arquivo à parte e troca: faltar luz no meio não estraga a escolha.
            var temp = paths.SettingsFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new Settings(full), Json));
            File.Move(temp, paths.SettingsFile, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Volta os dados de uma cópia, mantendo as contas de hoje. Devolve a frase do problema, ou null.
    /// Tudo é preparado e conferido numa cópia de trabalho; o banco só muda no último passo.
    /// </summary>
    public string? Restore(string? fileName, AppDbContext db)
    {
        const string Invalid = "Esse arquivo não é uma cópia da biblioteca.";
        const string Busy = "O sistema está ocupado. Tente de novo.";
        lock (_gate)
        {
            // Só aceita um nome que esteja na lista: nada de caminhos escritos à mão.
            if (fileName is null || !Files().Contains(fileName)) return Invalid;
            var staged = Path.Combine(paths.DataDir, "restaurando.tmp");

            try
            {
                TryDelete(staged);
                using (var source = Open(Path.Combine(Folder, fileName), SqliteOpenMode.ReadOnly))
                {
                    if (!IsLibrary(source, db.Database.GetMigrations().ToArray())) return Invalid;
                    using var work = Open(staged, SqliteOpenMode.ReadWriteCreate);
                    source.BackupDatabase(work);
                    Execute(work, "DROP TABLE IF EXISTS __EFMigrationsLock");
                }

                if (!Upgrade(staged, db)) return Invalid;
                KeepCurrentAccounts(staged);
                if (!CopyBefore("restaurar")) return Failed;

                using var ready = Open(staged, SqliteOpenMode.ReadOnly);
                using var target = Open(paths.DatabaseFile, SqliteOpenMode.ReadWrite);
                ready.BackupDatabase(target);
                return null;
            }
            catch (SqliteException e)
            {
                ErrorLog.Write(paths, e);
                // 5 e 6: o banco está em uso por outra gravação.
                return e.SqliteErrorCode is 5 or 6 ? Busy : Invalid;
            }
            finally
            {
                TryDelete(staged);
            }
        }
    }

    /// <summary>Atualiza a estrutura de uma cópia antiga e confere se não falta nenhuma tabela.</summary>
    private static bool Upgrade(string file, AppDbContext current)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={file};Pooling=False").Options;
        using var staged = new AppDbContext(options);
        staged.Database.Migrate();

        using var db = Open(file, SqliteOpenMode.ReadOnly);
        var tables = Read(db, "SELECT name FROM sqlite_master WHERE type = 'table'");
        return current.Model.GetEntityTypes().All(t => tables.Contains(t.GetTableName()!));
    }

    private void KeepCurrentAccounts(string file)
    {
        using var db = Open(file, SqliteOpenMode.ReadWrite);
        using (var attach = db.CreateCommand())
        {
            attach.CommandText = "ATTACH DATABASE $live AS atual";
            attach.Parameters.AddWithValue("$live", paths.DatabaseFile);
            attach.ExecuteNonQuery();
        }

        using var transaction = db.BeginTransaction();
        foreach (var table in AccountTables.Reverse()) Execute(db, $"DELETE FROM main.{table}", transaction);
        foreach (var table in AccountTables)
            Execute(db, $"INSERT INTO main.{table} SELECT * FROM atual.{table}", transaction);
        transaction.Commit();
    }

    /// <summary>Confere se é um banco íntegro deste sistema, sem comandos escondidos.</summary>
    private static bool IsLibrary(SqliteConnection db, string[] known)
    {
        if (Read(db, "PRAGMA quick_check") is not ["ok"]) return false;
        if (Read(db, "SELECT name FROM sqlite_master WHERE type IN ('trigger','view')").Count > 0) return false;
        var tables = Read(db, "SELECT name FROM sqlite_master WHERE type = 'table'");
        if (!new[] { "__EFMigrationsHistory", "AspNetUsers", "Books" }.All(tables.Contains)) return false;

        // O histórico tem de ser o começo do nosso, sem buracos: senão a atualização quebra o banco.
        var applied = Read(db, "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId");
        return applied.Count > 0 && applied.SequenceEqual(known.Take(applied.Count));
    }

    private static List<string> Read(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read()) values.Add(reader.GetString(0));
        return values;
    }

    private static void Execute(SqliteConnection db, string sql, SqliteTransaction? transaction = null)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Se faltar luz enquanto o banco é atualizado, fica uma trava que impede o sistema de abrir
    /// para sempre. Ao iniciar, com só uma cópia do programa aberta, ela pode ser apagada.
    /// </summary>
    public void ClearMigrationLock()
    {
        if (!File.Exists(paths.DatabaseFile)) return;
        using var db = Open(paths.DatabaseFile, SqliteOpenMode.ReadWrite);
        if (Read(db, "SELECT name FROM sqlite_master WHERE name = '__EFMigrationsLock'").Count > 0)
            Execute(db, "DELETE FROM __EFMigrationsLock");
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

/// <summary>Atualiza a cópia do dia de hora em hora, para ela ter o trabalho de hoje.</summary>
public sealed class DailyBackup(BackupService backup, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stop)) backup.Copy(overwrite: true);
        }
        catch (OperationCanceledException)
        {
            // O sistema está fechando.
        }
    }
}
