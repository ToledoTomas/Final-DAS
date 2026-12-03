using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class EmpleadoRepository : IEmpleadoRepository
{
    private readonly AppDbContext _db;

    public EmpleadoRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    private IQueryable<Empleado> QueryWithDetails()
        => _db.Empleados
            .Include(e => e.Area)
            .Include(e => e.Rol)
            .Include(e => e.ConceptosAsignados)
                .ThenInclude(ec => ec.ConceptoSalarial);

    public async Task<IReadOnlyList<Empleado>> GetAllWithDetailsAsync(
        int? areaId = null,
        string? busqueda = null,
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        var query = QueryWithDetails();

        if (areaId.HasValue)
            query = query.Where(e => e.AreaId == areaId.Value);

        if (soloActivos)
            query = query.Where(e => e.Activo);

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var term = busqueda.Trim().ToLower();
            query = query.Where(e =>
                e.Nombre.ToLower().Contains(term) ||
                e.Apellido.ToLower().Contains(term) ||
                (e.Nombre + " " + e.Apellido).ToLower().Contains(term) ||
                e.Dni.ToLower().Contains(term) ||
                e.Legajo.ToString().Contains(term));
        }

        return await query.OrderBy(e => e.Legajo).ToListAsync(ct);
    }

    public Task<Empleado?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default)
        => QueryWithDetails().FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Empleado>> GetByIdsWithDetailsAsync(
        IEnumerable<int> ids,
        CancellationToken ct = default)
    {
        var idList = ids?.Distinct().ToList() ?? [];
        if (idList.Count == 0)
            return Array.Empty<Empleado>();

        return await QueryWithDetails()
            .Where(e => idList.Contains(e.Id))
            .OrderBy(e => e.Legajo)
            .ToListAsync(ct);
    }

    public Task<Empleado?> GetByLegajoAsync(int legajo, CancellationToken ct = default)
        => QueryWithDetails().FirstOrDefaultAsync(e => e.Legajo == legajo, ct);

    public async Task<bool> ExistsByLegajoAsync(int legajo, int? excluirId = null, CancellationToken ct = default)
    {
        var query = _db.Empleados.Where(e => e.Legajo == legajo);
        if (excluirId.HasValue)
            query = query.Where(e => e.Id != excluirId.Value);

        return await query.AnyAsync(ct);
    }

    public async Task<bool> ExistsByDniAsync(string dni, int? excluirId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dni))
            return false;

        var target = dni.Trim();
        var query = _db.Empleados.Where(e => e.Dni == target);
        if (excluirId.HasValue)
            query = query.Where(e => e.Id != excluirId.Value);

        return await query.AnyAsync(ct);
    }

    public async Task AddAsync(Empleado empleado, CancellationToken ct = default)
        => await _db.Empleados.AddAsync(empleado, ct);

    public void Update(Empleado empleado)
    {
        var entry = _db.Entry(empleado);
        if (entry.State == EntityState.Detached)
        {
            _db.Empleados.Update(empleado);
            return;
        }

        if (entry.State == EntityState.Added)
            return;

        // Reconcilia EmpleadoConceptos tras ReemplazarConceptos (Clear + Add) preservando instancias ya rastreadas
        var deseados = empleado.ConceptosAsignados.ToList();
        var trackedConceptos = _db.ChangeTracker.Entries<EmpleadoConcepto>()
            .Where(e => e.Entity.EmpleadoId == empleado.Id)
            .ToList();

        foreach (var tracked in trackedConceptos)
        {
            var coincidente = deseados.FirstOrDefault(c => c.ConceptoSalarialId == tracked.Entity.ConceptoSalarialId);
            if (coincidente is null)
            {
                tracked.State = EntityState.Deleted;
                continue;
            }

            if (!ReferenceEquals(tracked.Entity, coincidente))
            {
                empleado.ConceptosAsignados.Remove(coincidente);
                empleado.ConceptosAsignados.Add(tracked.Entity);
            }

            if (tracked.State == EntityState.Deleted)
                tracked.State = EntityState.Unchanged;
        }

        foreach (var nuevo in deseados)
        {
            if (!trackedConceptos.Any(t => t.Entity.ConceptoSalarialId == nuevo.ConceptoSalarialId))
            {
                var nuevoEntry = _db.Entry(nuevo);
                if (nuevoEntry.State == EntityState.Detached)
                    nuevoEntry.State = EntityState.Added;
            }
        }
    }
}
