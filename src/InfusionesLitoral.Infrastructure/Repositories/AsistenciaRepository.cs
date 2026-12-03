using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class AsistenciaRepository : IAsistenciaRepository
{
    private readonly AppDbContext _db;

    public AsistenciaRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<Asistencia>> GetByPeriodoAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default)
    {
        if (anio is < 1 or > 9999 || mes is < 1 or > 12)
            return Array.Empty<Asistencia>();

        var query = _db.Asistencias.Include(a => a.Empleado).AsQueryable();

        if (empleadoId.HasValue)
            query = query.Where(a => a.EmpleadoId == empleadoId.Value);

        if (anio.HasValue && mes.HasValue)
        {
            var inicio = new DateOnly(anio.Value, mes.Value, 1);
            var fin = inicio.AddMonths(1);
            query = query.Where(a => a.Fecha >= inicio && a.Fecha < fin);
        }
        else if (anio.HasValue)
        {
            var inicio = new DateOnly(anio.Value, 1, 1);
            var fin = new DateOnly(anio.Value, 12, 31);
            query = query.Where(a => a.Fecha >= inicio && a.Fecha <= fin);
        }
        else if (mes.HasValue)
        {
            query = query.Where(a => a.Fecha.Month == mes.Value);
        }

        return await query
            .OrderBy(a => a.Fecha)
            .ThenBy(a => a.Empleado != null ? a.Empleado.Legajo : a.EmpleadoId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Asistencia>> GetByEmpleadosYPeriodoAsync(
        IEnumerable<int> empleadoIds,
        int anio,
        int mes,
        CancellationToken ct = default)
    {
        var idList = empleadoIds?.Distinct().ToList() ?? [];
        if (idList.Count == 0 || anio is < 1 or > 9999 || mes is < 1 or > 12)
            return Array.Empty<Asistencia>();

        var inicio = new DateOnly(anio, mes, 1);
        var fin = inicio.AddMonths(1);

        return await _db.Asistencias
            .Where(a => idList.Contains(a.EmpleadoId) && a.Fecha >= inicio && a.Fecha < fin)
            .OrderBy(a => a.Fecha)
            .ToListAsync(ct);
    }

    public Task<bool> ExistsAsync(int empleadoId, DateOnly fecha, CancellationToken ct = default)
        => _db.Asistencias.AnyAsync(a => a.EmpleadoId == empleadoId && a.Fecha == fecha, ct);

    public async Task AddAsync(Asistencia asistencia, CancellationToken ct = default)
        => await _db.Asistencias.AddAsync(asistencia, ct);

    public async Task AddRangeAsync(IEnumerable<Asistencia> asistencias, CancellationToken ct = default)
        => await _db.Asistencias.AddRangeAsync(asistencias, ct);
}
