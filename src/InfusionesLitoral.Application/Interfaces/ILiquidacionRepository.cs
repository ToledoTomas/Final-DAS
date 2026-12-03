using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface ILiquidacionRepository
{
    Task<IReadOnlyList<Liquidacion>> GetAllAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default);
    Task<Liquidacion?> GetByIdWithDetallesAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GetEmpleadoIdsLiquidadosEnPeriodoAsync(int anio, int mes, CancellationToken ct = default);
    Task<bool> ExistsAsync(int empleadoId, int anio, int mes, CancellationToken ct = default);
    Task AddAsync(Liquidacion liquidacion, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<Liquidacion> liquidaciones, CancellationToken ct = default);
    void Delete(Liquidacion liquidacion);
}
