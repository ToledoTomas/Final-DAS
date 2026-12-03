using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface IAreaRepository
{
    Task<IReadOnlyList<Area>> GetAllAsync(bool soloActivas = false, CancellationToken ct = default);
    Task<Area?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default);
    Task<bool> HasActiveRolesOrEmployeesAsync(int areaId, CancellationToken ct = default);
    Task AddAsync(Area area, CancellationToken ct = default);
    void Update(Area area);
}
