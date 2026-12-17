using Biblioteca.Api.Features.Books;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Data;

/// <summary>A porta de entrada do banco. As tabelas do login vêm do IdentityDbContext.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Book> Books => Set<Book>();
}