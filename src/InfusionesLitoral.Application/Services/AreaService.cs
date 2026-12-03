using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Application.Services;

public interface IAreaService
{
    Task<IReadOnlyList<AreaDto>> ListarAsync(bool soloActivas = false, CancellationToken ct = default);
    Task<Result<AreaDto>> CrearAsync(CrearAreaDto dto, CancellationToken ct = default);
    Task<Result<AreaDto>> ActualizarAsync(ActualizarAreaDto dto, CancellationToken ct = default);
    Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default);
}

public class AreaService : IAreaService
{
    private readonly IUnitOfWork _uow;

    public AreaService(IUnitOfWork uow)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
    }

    public async Task<IReadOnlyList<AreaDto>> ListarAsync(bool soloActivas = false, CancellationToken ct = default)
    {
        var areas = await _uow.Areas.GetAllAsync(soloActivas, ct);
        return areas.Select(MapToDto).ToList();
    }

    public async Task<Result<AreaDto>> CrearAsync(CrearAreaDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<AreaDto>.Failure("Los datos del área son obligatorios.");

        try
        {
            var area = new Area(dto.Nombre);

            if (await _uow.Areas.ExistsByNombreAsync(area.Nombre, null, ct))
                return Result<AreaDto>.Failure("Ya existe un área con ese nombre.");

            await _uow.Areas.AddAsync(area, ct);
            await _uow.SaveChangesAsync(ct);

            return Result<AreaDto>.Success(MapToDto(area));
        }
        catch (DomainException ex)
        {
            return Result<AreaDto>.Failure(ex.Message);
        }
    }

    public async Task<Result<AreaDto>> ActualizarAsync(ActualizarAreaDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<AreaDto>.Failure("Los datos del área son obligatorios.");

        var area = await _uow.Areas.GetByIdAsync(dto.Id, ct);
        if (area is null)
            return Result<AreaDto>.Failure("No se encontró el área especificada.");

        if (!string.IsNullOrWhiteSpace(dto.Nombre) &&
            await _uow.Areas.ExistsByNombreAsync(dto.Nombre, dto.Id, ct))
        {
            return Result<AreaDto>.Failure("Ya existe otra área con ese nombre.");
        }

        try
        {
            area.ActualizarNombre(dto.Nombre);
            _uow.Areas.Update(area);
            await _uow.SaveChangesAsync(ct);

            return Result<AreaDto>.Success(MapToDto(area));
        }
        catch (DomainException ex)
        {
            return Result<AreaDto>.Failure(ex.Message);
        }
    }

    public async Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default)
    {
        var area = await _uow.Areas.GetByIdAsync(id, ct);
        if (area is null)
            return Result.Failure("No se encontró el área especificada.");

        if (!activo && await _uow.Areas.HasActiveRolesOrEmployeesAsync(id, ct))
            return Result.Failure("No se puede desactivar el área porque tiene roles o empleados activos asociados.");

        if (activo)
            area.Activar();
        else
            area.Desactivar();

        _uow.Areas.Update(area);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    private static AreaDto MapToDto(Area area)
        => new(area.Id, area.Nombre, area.Activo);
}
