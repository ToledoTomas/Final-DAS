using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface IFeriadoRepository
{
    Task<IReadOnlyList<Feriado>> GetAllAsync(int? anio = null, CancellationToken ct = default);
    Task<Feriado?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsByFechaAsync(DateOnly fecha, CancellationToken ct = default);
    Task AddAsync(Feriado feriado, CancellationToken ct = default);
    void Delete(Feriado feriado);
}
