namespace Biblioteca.Api.Features.Readers;

public enum ReaderType { Student, Teacher, Staff }

/// <summary>Só o necessário sobre a pessoa (LGPD): nome, tipo e turma.</summary>
public sealed class Reader
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ReaderType Type { get; set; }
    public string? ClassName { get; set; }
    public bool Archived { get; set; }

    /// <summary>Nome normalizado, para a busca.</summary>
    public string SearchText { get; set; } = "";
}
