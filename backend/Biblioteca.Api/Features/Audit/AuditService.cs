using Biblioteca.Api.Data;

namespace Biblioteca.Api.Features.Audit;

public interface IAuditService
{
    Task Record(string action, string detail);
}

/// <summary>Anota quem fez o quê e quando.</summary>
public sealed class AuditService(AppDbContext db, IHttpContextAccessor http, TimeProvider clock) : IAuditService
{
    public async Task Record(string action, string detail)
    {
        db.Audit.Add(new AuditEntry
        {
            At = clock.GetLocalNow(),
            User = http.HttpContext?.User.Identity?.Name ?? "",
            Action = action,
            Detail = detail
        });
        await db.SaveChangesAsync();
    }
}
