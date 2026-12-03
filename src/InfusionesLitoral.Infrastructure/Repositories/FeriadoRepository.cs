using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class FeriadoRepository : IFeriadoRepository
{
    private readonly AppDbContext _db;

    public FeriadoRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<Feriado>> GetAllAsync(int? anio = null, CancellationToken ct = default)
    {
        if (anio is < 1 or > 9999)
            return Array.Empty<Feriado>();

        var query = _db.Feriados.AsQueryable();
        if (anio.HasValue)
        {
            var inicio = new DateOnly(anio.Value, 1, 1);
            var fin = new DateOnly(anio.Value, 12, 31);
            query = query.Where(f => f.Fecha >= inicio && f.Fecha <= fin);
        }

        return await query.OrderBy(f => f.Fecha).ToListAsync(ct);
    }

    public Task<Feriado?> GetByIdAsync(int id, CancellationToken ct = default)
        => _db.Feriados.FirstOrDefaultAsync(f => f.Id == id, ct);

    public Task<bool> ExistsByFechaAsync(DateOnly fecha, CancellationToken ct = default)
        => _db.Feriados.AnyAsync(f => f.Fecha == fecha, ct);

    public async Task AddAsync(Feriado feriado, CancellationToken ct = default)
        => await _db.Feriados.AddAsync(feriado, ct);

    public void Delete(Feriado feriado)
        => _db.Feriados.Remove(feriado);
}
