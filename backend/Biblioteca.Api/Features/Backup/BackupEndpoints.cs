using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Audit;
using Biblioteca.Api.Features.Auth;
using Biblioteca.Api.Features.Loans;

namespace Biblioteca.Api.Features.Backup;

public record FolderInput(string? Folder);
public record RestoreInput(string? FileName);

public static class BackupEndpoints
{
    public static void MapBackup(this RouteGroupBuilder api)
    {
        var backup = api.MapGroup("/backup");

        backup.MapGet("", Status);

        backup.MapPost("", (BackupService service) =>
            service.Copy(overwrite: true) ? Status(service) : ApiError.BadRequest(BackupService.Failed));

        backup.MapPut("/folder", (FolderInput body, BackupService service) =>
        {
            if (!service.SetFolder(body.Folder))
                return ApiError.BadRequest("Não dá para usar essa pasta. Escreva o caminho completo, como E:\\Biblioteca.");
            service.Copy(overwrite: true);
            return Status(service);
        }).RequireAuthorization(Accounts.AdminOnly);

        // Segura a mesma trava dos empréstimos: nada é gravado enquanto os dados são trocados.
        backup.MapPost("/restore", (RestoreInput body, BackupService service, LoanService loans, AppDbContext db,
            IAuditService audit) => loans.Locked(async () =>
            {
                if (service.Restore(body.FileName, db) is { } problem) return ApiError.BadRequest(problem);
                await audit.Record("restore", body.FileName!);
                return Results.Ok();
            }))
            .RequireAuthorization(Accounts.AdminOnly);
    }

    private static IResult Status(BackupService service) => Results.Ok(new
    {
        folder = service.Folder,
        lastBackupOn = service.LastBackupOn,
        warning = service.Warning,
        files = service.Files()
    });
}
