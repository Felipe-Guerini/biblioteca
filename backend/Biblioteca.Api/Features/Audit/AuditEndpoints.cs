using Biblioteca.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Audit;

public static class AuditEndpoints
{
    public static void MapAudit(this RouteGroupBuilder api) => api.MapGet("/audit", async (AppDbContext db, int? limit) =>
        Results.Ok(await db.Audit.AsNoTracking()
            .OrderByDescending(a => a.Id)
            .Take(Math.Clamp(limit ?? 100, 1, 500))
            .ToListAsync()));
}
