using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class LiquidacionRepository : ILiquidacionRepository
{
    private readonly AppDbContext _db;

    public LiquidacionRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<Liquidacion>> GetAllAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default)
    {
        var query = _db.Liquidaciones.Include(l => l.Empleado).AsQueryable();

        if (anio.HasValue)
            query = query.Where(l => l.Anio == anio.Value);

        if (mes.HasValue)
            query = query.Where(l => l.Mes == mes.Value);

        if (empleadoId.HasValue)
            query = query.Where(l => l.EmpleadoId == empleadoId.Value);

        return await query
            .OrderByDescending(l => l.Anio)
            .ThenByDescending(l => l.Mes)
            .ThenBy(l => l.Empleado != null ? l.Empleado.Legajo : l.EmpleadoId)
            .ToListAsync(ct);
    }

    public Task<Liquidacion?> GetByIdWithDetallesAsync(int id, CancellationToken ct = default)
        => _db.Liquidaciones
            .Include(l => l.Empleado)
            .Include(l => l.Detalles)
            .FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<IReadOnlyList<int>> GetEmpleadoIdsLiquidadosEnPeriodoAsync(
        int anio,
        int mes,
        CancellationToken ct = default)
        => await _db.Liquidaciones
            .Where(l => l.Anio == anio && l.Mes == mes)
            .Select(l => l.EmpleadoId)
            .ToListAsync(ct);

    public Task<bool> ExistsAsync(int empleadoId, int anio, int mes, CancellationToken ct = default)
        => _db.Liquidaciones.AnyAsync(l => l.EmpleadoId == empleadoId && l.Anio == anio && l.Mes == mes, ct);

    public async Task AddAsync(Liquidacion liquidacion, CancellationToken ct = default)
        => await _db.Liquidaciones.AddAsync(liquidacion, ct);

    public async Task AddRangeAsync(IEnumerable<Liquidacion> liquidaciones, CancellationToken ct = default)
        => await _db.Liquidaciones.AddRangeAsync(liquidaciones, ct);

    public void Delete(Liquidacion liquidacion)
        => _db.Liquidaciones.Remove(liquidacion);
}
