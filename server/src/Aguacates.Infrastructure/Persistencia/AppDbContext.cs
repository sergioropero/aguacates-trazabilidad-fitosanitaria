using Aguacates.Domain.Aplicaciones;
using Aguacates.Domain.Lotes;
using Microsoft.EntityFrameworkCore;

namespace Aguacates.Infrastructure.Persistencia;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Lote> Lotes => Set<Lote>();
    public DbSet<Aplicacion> Aplicaciones => Set<Aplicacion>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Lote>(e =>
        {
            e.ToTable("lotes");
            e.HasKey(l => new { l.FincaCodigo, l.Codigo });
            e.Property(l => l.Codigo).HasMaxLength(20);
            e.Property(l => l.FincaCodigo).HasMaxLength(10);
            e.Property(l => l.AreaHa).HasPrecision(9, 2);
        });

        b.Entity<Aplicacion>(e =>
        {
            e.ToTable("aplicaciones");
            e.HasKey(a => a.Id);
            e.Property(a => a.LoteCodigo).HasMaxLength(20);
            e.Property(a => a.FincaCodigo).HasMaxLength(10);
            e.Property(a => a.ProductoCodigo).HasMaxLength(20);
            e.Property(a => a.CedulaAplicador).HasMaxLength(10);
            e.Property(a => a.IdempotencyKey).HasMaxLength(100);
            e.Property(a => a.Cantidad).HasPrecision(12, 2);
            e.Property(a => a.DosisPorHa).HasPrecision(18, 6);
            e.Property(a => a.DosisMaximaPorHa).HasPrecision(9, 3);
            e.HasOne<Lote>().WithMany().HasForeignKey(a => new { a.FincaCodigo, a.LoteCodigo }).OnDelete(DeleteBehavior.Restrict);

            // Lectura del estado (D-04): fecha máxima de cosecha y de reingreso por lote sin recorrer otras fincas.
            e.HasIndex(a => new { a.FincaCodigo, a.LoteCodigo, a.CosechaDesdeUtc });
            e.HasIndex(a => new { a.FincaCodigo, a.LoteCodigo, a.ReingresoDesdeUtc });
            e.HasIndex(a => new { a.FincaCodigo, a.CosechaDesdeUtc });
            e.HasIndex(a => new { a.FincaCodigo, a.ReingresoDesdeUtc });
            e.HasIndex(a => new { a.FincaCodigo, a.DosisExcedida });
            // Reintentos idempotentes (D-08).
            e.HasIndex(a => new { a.FincaCodigo, a.IdempotencyKey }).IsUnique().HasFilter("IdempotencyKey IS NOT NULL");
        });
    }

    // Trazabilidad: una aplicación nunca se modifica ni se elimina.
    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        if (ChangeTracker.Entries<Aplicacion>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Applications are immutable: they cannot be modified or deleted.");
        return base.SaveChangesAsync(ct);
    }
}
