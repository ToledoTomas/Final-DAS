using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface IAsistenciaRepository
{
    Task<IReadOnlyList<Asistencia>> GetByPeriodoAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default);
    Task<IReadOnlyList<Asistencia>> GetByEmpleadosYPeriodoAsync(
        IEnumerable<int> empleadoIds,
        int anio,
        int mes,
        CancellationToken ct = default);
    Task<bool> ExistsAsync(int empleadoId, DateOnly fecha, CancellationToken ct = default);
    Task AddAsync(Asistencia asistencia, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<Asistencia> asistencias, CancellationToken ct = default);
}
