using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface IEmpleadoRepository
{
    Task<IReadOnlyList<Empleado>> GetAllWithDetailsAsync(
        int? areaId = null,
        string? busqueda = null,
        bool soloActivos = false,
        CancellationToken ct = default);
    Task<Empleado?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Empleado>> GetByIdsWithDetailsAsync(IEnumerable<int> ids, CancellationToken ct = default);
    Task<Empleado?> GetByLegajoAsync(int legajo, CancellationToken ct = default);
    Task<bool> ExistsByLegajoAsync(int legajo, int? excluirId = null, CancellationToken ct = default);
    Task<bool> ExistsByDniAsync(string dni, int? excluirId = null, CancellationToken ct = default);
    Task AddAsync(Empleado empleado, CancellationToken ct = default);
    void Update(Empleado empleado);
}
