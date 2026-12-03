using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Application.Interfaces;

public interface IRolRepository
{
    Task<IReadOnlyList<Rol>> GetAllAsync(int? areaId = null, bool soloActivos = false, CancellationToken ct = default);
    Task<Rol?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsByAreaAndNombreAsync(int areaId, string nombre, int? excluirId = null, CancellationToken ct = default);
    Task<bool> HasActiveEmployeesAsync(int rolId, CancellationToken ct = default);
    Task<bool> HasAnyEmployeesAsync(int rolId, CancellationToken ct = default);
    Task AddAsync(Rol rol, CancellationToken ct = default);
    void Update(Rol rol);
}
