using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class RolRepository : IRolRepository
{
    private readonly AppDbContext _db;

    public RolRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<Rol>> GetAllAsync(
        int? areaId = null,
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        var query = _db.Roles.Include(r => r.Area).AsQueryable();

        if (areaId.HasValue)
            query = query.Where(r => r.AreaId == areaId.Value);

        if (soloActivos)
            query = query.Where(r => r.Activo);

        return await query.OrderBy(r => r.Nombre).ToListAsync(ct);
    }

    public Task<Rol?> GetByIdAsync(int id, CancellationToken ct = default)
        => _db.Roles.Include(r => r.Area).FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<bool> ExistsByAreaAndNombreAsync(
        int areaId,
        string nombre,
        int? excluirId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            return false;

        var target = nombre.Trim().ToLower();
        var query = _db.Roles.Where(r => r.AreaId == areaId && r.Nombre.ToLower() == target);
        if (excluirId.HasValue)
            query = query.Where(r => r.Id != excluirId.Value);

        return await query.AnyAsync(ct);
    }

    public Task<bool> HasActiveEmployeesAsync(int rolId, CancellationToken ct = default)
        => _db.Empleados.AnyAsync(e => e.RolId == rolId && e.Activo, ct);

    public Task<bool> HasAnyEmployeesAsync(int rolId, CancellationToken ct = default)
        => _db.Empleados.AnyAsync(e => e.RolId == rolId, ct);

    public async Task AddAsync(Rol rol, CancellationToken ct = default)
        => await _db.Roles.AddAsync(rol, ct);

    public void Update(Rol rol)
    {
        var prevAutoDetect = _db.ChangeTracker.AutoDetectChangesEnabled;
        _db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            if (_db.Entry(rol).State == EntityState.Detached)
                _db.Roles.Update(rol);
        }
        finally
        {
            _db.ChangeTracker.AutoDetectChangesEnabled = prevAutoDetect;
        }
    }
}
