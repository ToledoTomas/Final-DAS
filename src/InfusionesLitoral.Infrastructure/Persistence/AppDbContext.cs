using InfusionesLitoral.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace InfusionesLitoral.Infrastructure.Persistence;

/// <summary>
/// Contexto de Entity Framework Core para la persistencia de Infusiones del Litoral S.A.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Area> Areas => Set<Area>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<Empleado> Empleados => Set<Empleado>();
    public DbSet<ConceptoSalarial> ConceptosSalariales => Set<ConceptoSalarial>();
    public DbSet<EmpleadoConcepto> EmpleadoConceptos => Set<EmpleadoConcepto>();
    public DbSet<Asistencia> Asistencias => Set<Asistencia>();
    public DbSet<Feriado> Feriados => Set<Feriado>();
    public DbSet<Liquidacion> Liquidaciones => Set<Liquidacion>();
    public DbSet<LiquidacionDetalle> LiquidacionDetalles => Set<LiquidacionDetalle>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var rolesConCambioDeArea = ObtenerRolesConCambioDeArea();
        if (rolesConCambioDeArea.Count == 0)
            return await base.SaveChangesAsync(cancellationToken);

        bool transaccionLocal = Database.CurrentTransaction is null && Database.IsRelational();
        await using var tx = transaccionLocal
            ? await Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            foreach (var (entry, _, nuevoAreaId) in rolesConCambioDeArea)
            {
                // AreaId integra la clave alternativa (Id, AreaId); se actualiza vía SQL dentro de la transacción
                // para evitar el bloqueo de ChangeTracker cuando el rol no tiene empleados asignados.
                await Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Roles SET AreaId = {nuevoAreaId} WHERE Id = {entry.Entity.Id}",
                    cancellationToken);

                entry.OriginalValues[nameof(Rol.AreaId)] = nuevoAreaId;
                entry.CurrentValues[nameof(Rol.AreaId)] = nuevoAreaId;
            }

            var guardados = await base.SaveChangesAsync(cancellationToken);

            if (tx is not null)
                await tx.CommitAsync(cancellationToken);

            return guardados + rolesConCambioDeArea.Count;
        }
        catch
        {
            foreach (var (entry, originalAreaId, _) in rolesConCambioDeArea)
                entry.OriginalValues[nameof(Rol.AreaId)] = originalAreaId;

            if (tx is not null)
                await tx.RollbackAsync(CancellationToken.None);

            throw;
        }
    }

    private List<(EntityEntry<Rol> Entry, int OriginalAreaId, int NuevoAreaId)> ObtenerRolesConCambioDeArea()
    {
        var prevAutoDetect = ChangeTracker.AutoDetectChangesEnabled;
        ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            var resultado = new List<(EntityEntry<Rol>, int, int)>();
            foreach (var entry in ChangeTracker.Entries<Rol>())
            {
                if (entry.State is EntityState.Unchanged or EntityState.Modified)
                {
                    int originalAreaId = entry.OriginalValues.GetValue<int>(nameof(Rol.AreaId));
                    if (entry.Entity.AreaId != originalAreaId)
                        resultado.Add((entry, originalAreaId, entry.Entity.AreaId));
                }
            }

            return resultado;
        }
        finally
        {
            ChangeTracker.AutoDetectChangesEnabled = prevAutoDetect;
        }
    }
}
