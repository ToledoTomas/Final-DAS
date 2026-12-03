using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class AreaRepository : IAreaRepository
{
    private readonly AppDbContext _db;

    public AreaRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<Area>> GetAllAsync(bool soloActivas = false, CancellationToken ct = default)
    {
        var query = _db.Areas.AsQueryable();
        if (soloActivas)
            query = query.Where(a => a.Activo);

        return await query.OrderBy(a => a.Nombre).ToListAsync(ct);
    }

    public Task<Area?> GetByIdAsync(int id, CancellationToken ct = default)
        => _db.Areas.FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            return false;

        var target = nombre.Trim().ToLower();
        var query = _db.Areas.Where(a => a.Nombre.ToLower() == target);
        if (excluirId.HasValue)
            query = query.Where(a => a.Id != excluirId.Value);

        return await query.AnyAsync(ct);
    }

    public async Task<bool> HasActiveRolesOrEmployeesAsync(int areaId, CancellationToken ct = default)
        => await _db.Roles.AnyAsync(r => r.AreaId == areaId && r.Activo, ct)
            || await _db.Empleados.AnyAsync(e => e.AreaId == areaId && e.Activo, ct);

    public async Task AddAsync(Area area, CancellationToken ct = default)
        => await _db.Areas.AddAsync(area, ct);

    public void Update(Area area)
    {
        if (_db.Entry(area).State == EntityState.Detached)
            _db.Areas.Update(area);
    }
}
