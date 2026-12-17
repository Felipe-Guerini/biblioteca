using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Biblioteca.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Common;

public enum LaunchMode { Normal, ResetPassword, Demo }

/// <summary>O que acontece ao clicar no atalho.</summary>
public static class Launcher
{
    public static readonly string[] Flags = ["--redefinir-senha", "--demo"];

    public static LaunchMode Parse(string[] args) =>
        args.Contains("--redefinir-senha") ? LaunchMode.ResetPassword :
        args.Contains("--demo") ? LaunchMode.Demo : LaunchMode.Normal;

    /// <summary>Apaga todas as contas. Livros, leitores e empréstimos ficam.</summary>
    public static Task ResetPassword(AppDbContext db) => db.Users.ExecuteDeleteAsync();

    /// <summary>Devolve null se o sistema já estiver aberto neste computador.</summary>
    public static Mutex? TryBecomeOnlyInstance(string dataDir)
    {
        // "C:/x", "C:\x" e "C:\x\" são a mesma pasta.
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDir)).ToUpperInvariant();
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))[..16];
        try
        {
            var mutex = new Mutex(initiallyOwned: false, $@"Global\Biblioteca-{key}", out var created);
            if (created) return mutex;
            mutex.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null; // aberto por outro usuário do Windows
        }
    }

    public static void OpenBrowser(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
}
