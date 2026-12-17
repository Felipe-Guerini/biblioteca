using Biblioteca.Api.Features.Audit;
using Biblioteca.Api.Features.Books;
using Biblioteca.Api.Features.Loans;
using Biblioteca.Api.Features.Readers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Biblioteca.Api.Data;

/// <summary>A porta de entrada do banco. As tabelas do login vêm do IdentityDbContext.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Reader> Readers => Set<Reader>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();
}