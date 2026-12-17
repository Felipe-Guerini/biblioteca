using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Data;

/// <summary>A porta de entrada do banco. As tabelas entram aqui nas próximas etapas.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options);
