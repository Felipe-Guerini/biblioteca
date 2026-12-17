namespace Biblioteca.Api.Features.Books;

public sealed class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public string Genre { get; set; } = "";
    public int Copies { get; set; }

    /// <summary>Arquivado sai das listas, mas continua no histórico.</summary>
    public bool Archived { get; set; }

    /// <summary>Título, autor e gênero já normalizados, um por linha, para a busca.</summary>
    public string SearchText { get; set; } = "";
}
