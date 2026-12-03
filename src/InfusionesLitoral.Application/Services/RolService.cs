using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Application.Services;

public interface IRolService
{
    Task<IReadOnlyList<RolDto>> ListarPorAreaAsync(int? areaId, bool soloActivos = false, CancellationToken ct = default);
    Task<Result<RolDto>> CrearAsync(CrearRolDto dto, CancellationToken ct = default);
    Task<Result<RolDto>> ActualizarAsync(ActualizarRolDto dto, CancellationToken ct = default);
    Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default);
}

public class RolService : IRolService
{
    private readonly IUnitOfWork _uow;

    public RolService(IUnitOfWork uow)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
    }

    public async Task<IReadOnlyList<RolDto>> ListarPorAreaAsync(
        int? areaId,
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        var roles = await _uow.Roles.GetAllAsync(areaId, soloActivos, ct);
        var areasPorId = roles.Any(r => r.Area is null)
            ? (await _uow.Areas.GetAllAsync(false, ct)).ToDictionary(a => a.Id, a => a.Nombre)
            : null;

        return roles.Select(r => MapToDto(
            r,
            r.Area?.Nombre ?? (areasPorId is not null && areasPorId.TryGetValue(r.AreaId, out var nombre) ? nombre : string.Empty)))
            .ToList();
    }

    public async Task<Result<RolDto>> CrearAsync(CrearRolDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<RolDto>.Failure("Los datos del rol son obligatorios.");

        var area = await _uow.Areas.GetByIdAsync(dto.AreaId, ct);
        if (area is null)
            return Result<RolDto>.Failure("El área seleccionada no existe.");

        if (!area.Activo)
            return Result<RolDto>.Failure("No se puede crear un rol en un área inactiva.");

        if (!string.IsNullOrWhiteSpace(dto.Nombre) &&
            await _uow.Roles.ExistsByAreaAndNombreAsync(dto.AreaId, dto.Nombre, null, ct))
        {
            return Result<RolDto>.Failure("Ya existe un rol con ese nombre en el área seleccionada.");
        }

        try
        {
            var rol = new Rol(dto.Nombre, area, dto.SueldoBase);

            await _uow.Roles.AddAsync(rol, ct);
            await _uow.SaveChangesAsync(ct);

            return Result<RolDto>.Success(MapToDto(rol, area.Nombre));
        }
        catch (DomainException ex)
        {
            return Result<RolDto>.Failure(ex.Message);
        }
    }

    public async Task<Result<RolDto>> ActualizarAsync(ActualizarRolDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<RolDto>.Failure("Los datos del rol son obligatorios.");

        var rol = await _uow.Roles.GetByIdAsync(dto.Id, ct);
        if (rol is null)
            return Result<RolDto>.Failure("No se encontró el rol especificado.");

        var area = await _uow.Areas.GetByIdAsync(dto.AreaId, ct);
        if (area is null)
            return Result<RolDto>.Failure("El área seleccionada no existe.");

        if (rol.AreaId != dto.AreaId)
        {
            if (!area.Activo)
                return Result<RolDto>.Failure("No se puede asignar el rol a un área inactiva.");

            if (await _uow.Roles.HasAnyEmployeesAsync(rol.Id, ct))
                return Result<RolDto>.Failure("No se puede cambiar el área de un rol que tiene empleados asignados.");
        }

        if (!string.IsNullOrWhiteSpace(dto.Nombre) &&
            await _uow.Roles.ExistsByAreaAndNombreAsync(dto.AreaId, dto.Nombre, dto.Id, ct))
        {
            return Result<RolDto>.Failure("Ya existe otro rol con ese nombre en el área seleccionada.");
        }

        try
        {
            rol.Actualizar(dto.Nombre, dto.SueldoBase);
            if (rol.AreaId != dto.AreaId)
                rol.CambiarArea(dto.AreaId);

            _uow.Roles.Update(rol);
            await _uow.SaveChangesAsync(ct);

            return Result<RolDto>.Success(MapToDto(rol, area.Nombre));
        }
        catch (DomainException ex)
        {
            return Result<RolDto>.Failure(ex.Message);
        }
    }

    public async Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default)
    {
        var rol = await _uow.Roles.GetByIdAsync(id, ct);
        if (rol is null)
            return Result.Failure("No se encontró el rol especificado.");

        if (activo)
        {
            var area = await _uow.Areas.GetByIdAsync(rol.AreaId, ct);
            if (area is null || !area.Activo)
                return Result.Failure("No se puede reactivar el rol porque su área asociada está inactiva.");

            rol.Activar();
        }
        else
        {
            if (await _uow.Roles.HasActiveEmployeesAsync(id, ct))
                return Result.Failure("No se puede desactivar el rol porque tiene empleados activos asignados.");

            rol.Desactivar();
        }

        _uow.Roles.Update(rol);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    private static RolDto MapToDto(Rol rol, string areaNombre)
        => new(rol.Id, rol.Nombre, rol.AreaId, areaNombre, rol.SueldoBase, rol.Activo);
}
