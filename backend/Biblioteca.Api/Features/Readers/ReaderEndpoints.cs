using Biblioteca.Api.Common;
using Biblioteca.Api.Data;
using Biblioteca.Api.Features.Audit;
using Biblioteca.Api.Features.Loans;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Features.Readers;

public record ReaderInput(string? Name, string? Type, string? ClassName);
public record ReaderDto(int Id, string Name, string Type, string? ClassName);

/// <summary>Rotas dos leitores: listar, cadastrar, alterar e arquivar.</summary>
public static class ReaderEndpoints
{
    private const string Missing = "Leitor não encontrado. Atualize a tela.";

    public static void MapReaders(this RouteGroupBuilder api)
    {
        var readers = api.MapGroup("/readers");
        readers.MapGet("", List);
        readers.MapPost("", Create);
        readers.MapPut("/{id:int}", Update);
        readers.MapDelete("/{id:int}", Archive);
    }

    private static ReaderDto ToDto(Reader r) => new(r.Id, r.Name, r.Type.ToString().ToLowerInvariant(), r.ClassName);

    private static async Task<IResult> List(AppDbContext db, string? q)
    {
        var term = TextNormalizer.Normalize(q ?? "");
        var found = await db.Readers.AsNoTracking()
            .Where(r => !r.Archived && r.SearchText.Contains(term))
            .OrderBy(r => r.SearchText)
            .ToListAsync();
        return Results.Ok(found.Select(ToDto));
    }

    private static async Task<IResult> Create(ReaderInput body, AppDbContext db)
    {
        var reader = new Reader();
        if (Fill(reader, body) is { } problem) return ApiError.BadRequest(problem);

        db.Readers.Add(reader);
        await db.SaveChangesAsync();
        return Results.Ok(ToDto(reader));
    }

    private static async Task<IResult> Update(int id, ReaderInput body, AppDbContext db)
    {
        var reader = await db.Readers.FirstOrDefaultAsync(r => r.Id == id && !r.Archived);
        if (reader is null) return ApiError.NotFound(Missing);
        if (Fill(reader, body) is { } problem) return ApiError.BadRequest(problem);

        await db.SaveChangesAsync();
        return Results.Ok(ToDto(reader));
    }

    private static Task<IResult> Archive(int id, AppDbContext db, LoanService loans, IAuditService audit) => loans.Locked(async () =>
    {
        var reader = await db.Readers.FirstOrDefaultAsync(r => r.Id == id && !r.Archived);
        if (reader is null) return ApiError.NotFound(Missing);

        if (await db.Loans.AnyAsync(l => l.ReaderId == id && l.ReturnedOn == null))
            return ApiError.Conflict("Essa pessoa está com livro. Receba a devolução antes de arquivar.");

        reader.Archived = true;
        await db.SaveChangesAsync();
        await audit.Record("archive-reader", reader.Name);
        return Results.Ok();
    });

    private static string? Fill(Reader reader, ReaderInput input)
    {
        var name = input.Name?.Trim() ?? "";
        if (name.Length is 0 or > 120) return "Informe o nome, com até 120 letras.";

        ReaderType? type = input.Type switch
        {
            "student" => ReaderType.Student,
            "teacher" => ReaderType.Teacher,
            "staff" => ReaderType.Staff,
            _ => null
        };
        if (type is null) return "Escolha: aluno, professor ou funcionário.";

        // Turma só existe para aluno.
        var className = type == ReaderType.Student ? input.ClassName?.Trim() : null;
        if (type == ReaderType.Student && string.IsNullOrEmpty(className)) return "Informe a turma do aluno.";
        if (className?.Length > 30) return "A turma pode ter até 30 letras.";

        reader.Name = name;
        reader.Type = type.Value;
        reader.ClassName = className;
        reader.SearchText = TextNormalizer.Normalize(name);
        return null;
    }
}
