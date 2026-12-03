using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface IConceptoSalarialRepository
{
    Task<IReadOnlyList<ConceptoSalarial>> GetAllAsync(bool soloActivos = false, CancellationToken ct = default);
    Task<IReadOnlyList<ConceptoSalarial>> GetGlobalesActivosAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ConceptoSalarial>> GetNoGlobalesActivosAsync(CancellationToken ct = default);
    Task<ConceptoSalarial?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<ConceptoSalarial>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default);
    Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default);
    Task AddAsync(ConceptoSalarial concepto, CancellationToken ct = default);
    void Update(ConceptoSalarial concepto);
}
