namespace Biblioteca.Api.Common;

/// <summary>Recusa gravações pedidas por outro site aberto no mesmo navegador.</summary>
public static class OriginCheck
{
    public static void UseOriginCheck(this WebApplication app)
    {
        var allowed = app.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:5280"];

        app.Use(async (context, next) =>
        {
            var request = context.Request;
            var writes = HttpMethods.IsPost(request.Method) || HttpMethods.IsPut(request.Method) ||
                         HttpMethods.IsDelete(request.Method) || HttpMethods.IsPatch(request.Method);
            var origin = request.Headers.Origin.ToString();

            if (writes && request.Path.StartsWithSegments("/api") && origin.Length > 0 && !allowed.Contains(origin))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = "Pedido recusado." });
                return;
            }

            // As gravações só aceitam JSON: um formulário de outro site não passa.
            if (writes && request.ContentLength > 0 && !request.HasJsonContentType())
            {
                context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
                await context.Response.WriteAsJsonAsync(new { error = "Não deu para entender o pedido. Atualize a tela e tente de novo." });
                return;
            }

            await next(context);
        });
    }
}
