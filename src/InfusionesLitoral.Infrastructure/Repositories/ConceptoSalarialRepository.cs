using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Repositories;

public class ConceptoSalarialRepository : IConceptoSalarialRepository
{
    private readonly AppDbContext _db;

    public ConceptoSalarialRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<ConceptoSalarial>> GetAllAsync(bool soloActivos = false, CancellationToken ct = default)
    {
        var query = _db.ConceptosSalariales.AsQueryable();
        if (soloActivos)
            query = query.Where(c => c.Activo);

        return await query.OrderBy(c => c.Nombre).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ConceptoSalarial>> GetGlobalesActivosAsync(CancellationToken ct = default)
        => await _db.ConceptosSalariales
            .Where(c => c.Activo && c.EsGlobal)
            .OrderBy(c => c.Nombre)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ConceptoSalarial>> GetNoGlobalesActivosAsync(CancellationToken ct = default)
        => await _db.ConceptosSalariales
            .Where(c => c.Activo && !c.EsGlobal)
            .OrderBy(c => c.Nombre)
            .ToListAsync(ct);

    public Task<ConceptoSalarial?> GetByIdAsync(int id, CancellationToken ct = default)
        => _db.ConceptosSalariales.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<ConceptoSalarial>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var idList = ids?.Distinct().ToList() ?? [];
        if (idList.Count == 0)
            return Array.Empty<ConceptoSalarial>();

        return await _db.ConceptosSalariales
            .Where(c => idList.Contains(c.Id))
            .ToListAsync(ct);
    }

    public async Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            return false;

        var target = nombre.Trim().ToLower();
        var query = _db.ConceptosSalariales.Where(c => c.Nombre.ToLower() == target);
        if (excluirId.HasValue)
            query = query.Where(c => c.Id != excluirId.Value);

        return await query.AnyAsync(ct);
    }

    public async Task AddAsync(ConceptoSalarial concepto, CancellationToken ct = default)
        => await _db.ConceptosSalariales.AddAsync(concepto, ct);

    public void Update(ConceptoSalarial concepto)
    {
        if (_db.Entry(concepto).State == EntityState.Detached)
            _db.ConceptosSalariales.Update(concepto);
    }
}
