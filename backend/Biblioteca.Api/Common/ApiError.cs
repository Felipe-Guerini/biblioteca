namespace Biblioteca.Api.Common;

/// <summary>Erros da API: sempre { "error": "frase em português dizendo o que fazer" }.</summary>
public static class ApiError
{
    public static IResult BadRequest(string msg) => Results.BadRequest(new { error = msg });
    public static IResult NotFound(string msg) => Results.NotFound(new { error = msg });
    public static IResult Conflict(string msg) => Results.Conflict(new { error = msg });
}
