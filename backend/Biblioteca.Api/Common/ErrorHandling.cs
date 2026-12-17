using Microsoft.AspNetCore.Diagnostics;

namespace Biblioteca.Api.Common;

/// <summary>Nenhum detalhe técnico vai para a tela; o que aconteceu fica no erros.log.</summary>
public static class ErrorHandling
{
    public static void UseFriendlyErrors(this WebApplication app) => app.UseExceptionHandler(handler => handler.Run(async context =>
    {
        var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var (status, message) = error is BadHttpRequestException bad
            ? (bad.StatusCode, "Não deu para entender o pedido. Atualize a tela e tente de novo.")
            : (StatusCodes.Status500InternalServerError, "Algo deu errado. Tente de novo.");

        if (status == StatusCodes.Status500InternalServerError && error is not null)
            ErrorLog.Write(context.RequestServices.GetRequiredService<AppPaths>(), error);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { error = message });
    }));
}

public static class ErrorLog
{
    private const long MaxBytes = 1_000_000;
    private static readonly Lock Gate = new();

    public static void Write(AppPaths paths, Exception error)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(paths.DataDir);
                var file = Path.Combine(paths.DataDir, "erros.log");
                // Não deixa o arquivo encher o disco.
                if (File.Exists(file) && new FileInfo(file).Length > MaxBytes) File.Delete(file);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {error}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Sem onde escrever: não há o que fazer, e o sistema segue.
        }
    }
}
