using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Application.Services;

public interface IEmpleadoService
{
    Task<IReadOnlyList<EmpleadoDto>> ListarAsync(
        int? areaId = null,
        string? busqueda = null,
        bool soloActivos = false,
        CancellationToken ct = default);
    Task<Result<EmpleadoDetalleDto>> ObtenerPorIdAsync(int id, CancellationToken ct = default);
    Task<Result<EmpleadoDto>> CrearAsync(CrearEmpleadoDto dto, CancellationToken ct = default);
    Task<Result<EmpleadoDto>> ActualizarAsync(ActualizarEmpleadoDto dto, CancellationToken ct = default);
    Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default);
    Task<Result> AsignarConceptosAsync(int empleadoId, IEnumerable<int> conceptoIds, CancellationToken ct = default);
}

public class EmpleadoService : IEmpleadoService
{
    private readonly IUnitOfWork _uow;

    public EmpleadoService(IUnitOfWork uow)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
    }

    public async Task<IReadOnlyList<EmpleadoDto>> ListarAsync(
        int? areaId = null,
        string? busqueda = null,
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        var empleados = await _uow.Empleados.GetAllWithDetailsAsync(areaId, busqueda, soloActivos, ct);
        return empleados.Select(MapToDto).ToList();
    }

    public async Task<Result<EmpleadoDetalleDto>> ObtenerPorIdAsync(int id, CancellationToken ct = default)
    {
        var empleado = await _uow.Empleados.GetByIdWithDetailsAsync(id, ct);
        if (empleado is null)
            return Result<EmpleadoDetalleDto>.Failure("No se encontró el empleado especificado.");

        var detalle = new EmpleadoDetalleDto(
            empleado.Id,
            empleado.Legajo,
            empleado.Dni,
            empleado.Nombre,
            empleado.Apellido,
            empleado.NombreCompleto,
            empleado.FechaIngreso,
            empleado.AreaId,
            empleado.Area.Nombre,
            empleado.RolId,
            empleado.Rol.Nombre,
            empleado.ObtenerSueldoBase(),
            empleado.Activo,
            empleado.ConceptosAsignados.Select(c => c.ConceptoSalarialId).ToList());

        return Result<EmpleadoDetalleDto>.Success(detalle);
    }

    public async Task<Result<EmpleadoDto>> CrearAsync(CrearEmpleadoDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<EmpleadoDto>.Failure("Los datos del empleado son obligatorios.");

        var puesto = await ValidarPuestoAsync(dto.AreaId, dto.RolId, exigirActivos: true, ct);
        if (puesto.IsFailure)
            return Result<EmpleadoDto>.Failure(puesto.Error);

        if (await _uow.Empleados.ExistsByLegajoAsync(dto.Legajo, null, ct))
            return Result<EmpleadoDto>.Failure("Ya existe un empleado con ese número de legajo.");

        if (!string.IsNullOrWhiteSpace(dto.Dni) &&
            await _uow.Empleados.ExistsByDniAsync(dto.Dni.Trim(), null, ct))
        {
            return Result<EmpleadoDto>.Failure("Ya existe un empleado con ese DNI.");
        }

        try
        {
            var (area, rol) = puesto.Value;
            var empleado = new Empleado(
                dto.Legajo,
                dto.Dni,
                dto.Nombre,
                dto.Apellido,
                dto.FechaIngreso,
                area,
                rol);

            await _uow.Empleados.AddAsync(empleado, ct);
            await _uow.SaveChangesAsync(ct);

            return Result<EmpleadoDto>.Success(MapToDto(empleado));
        }
        catch (DomainException ex)
        {
            return Result<EmpleadoDto>.Failure(ex.Message);
        }
    }

    public async Task<Result<EmpleadoDto>> ActualizarAsync(ActualizarEmpleadoDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<EmpleadoDto>.Failure("Los datos del empleado son obligatorios.");

        var empleado = await _uow.Empleados.GetByIdWithDetailsAsync(dto.Id, ct);
        if (empleado is null)
            return Result<EmpleadoDto>.Failure("No se encontró el empleado especificado.");

        var puesto = await ValidarPuestoAsync(
            dto.AreaId,
            dto.RolId,
            exigirActivos: dto.AreaId != empleado.AreaId || dto.RolId != empleado.RolId,
            ct);
        if (puesto.IsFailure)
            return Result<EmpleadoDto>.Failure(puesto.Error);

        if (!string.IsNullOrWhiteSpace(dto.Dni) &&
            await _uow.Empleados.ExistsByDniAsync(dto.Dni.Trim(), dto.Id, ct))
        {
            return Result<EmpleadoDto>.Failure("Ya existe otro empleado con ese DNI.");
        }

        try
        {
            var (area, rol) = puesto.Value;
            empleado.ActualizarDatosPersonales(dto.Dni, dto.Nombre, dto.Apellido, dto.FechaIngreso);
            empleado.AsignarPuesto(area, rol);

            _uow.Empleados.Update(empleado);
            await _uow.SaveChangesAsync(ct);

            return Result<EmpleadoDto>.Success(MapToDto(empleado));
        }
        catch (DomainException ex)
        {
            return Result<EmpleadoDto>.Failure(ex.Message);
        }
    }

    public async Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default)
    {
        var empleado = await _uow.Empleados.GetByIdWithDetailsAsync(id, ct);
        if (empleado is null)
            return Result.Failure("No se encontró el empleado especificado.");

        if (activo)
        {
            if (!empleado.Area.Activo || !empleado.Rol.Activo)
                return Result.Failure("No se puede reactivar el empleado porque su área o rol asociado está inactivo.");

            empleado.Activar();
        }
        else
        {
            empleado.Desactivar();
        }

        _uow.Empleados.Update(empleado);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result> AsignarConceptosAsync(
        int empleadoId,
        IEnumerable<int> conceptoIds,
        CancellationToken ct = default)
    {
        if (conceptoIds is null)
            return Result.Failure("La lista de conceptos salariales no puede ser nula.");

        var empleado = await _uow.Empleados.GetByIdWithDetailsAsync(empleadoId, ct);
        if (empleado is null)
            return Result.Failure("No se encontró el empleado especificado.");

        var idsUnicos = conceptoIds.Distinct().ToList();
        if (idsUnicos.Any(id => id <= 0))
            return Result.Failure("Los identificadores de conceptos salariales deben ser positivos.");

        if (idsUnicos.Count > 0)
        {
            var conceptos = await _uow.ConceptosSalariales.GetByIdsAsync(idsUnicos, ct);
            if (conceptos.Count != idsUnicos.Count)
                return Result.Failure("Uno o más conceptos salariales seleccionados no existen.");

            if (conceptos.Any(c => !c.Activo))
                return Result.Failure("Solo se pueden asignar conceptos salariales activos.");

            if (conceptos.Any(c => c.EsGlobal))
                return Result.Failure("Los conceptos globales se aplican automáticamente a todos los empleados y no deben asignarse manualmente.");
        }

        try
        {
            empleado.ReemplazarConceptos(idsUnicos);
            _uow.Empleados.Update(empleado);
            await _uow.SaveChangesAsync(ct);

            return Result.Success();
        }
        catch (DomainException ex)
        {
            return Result.Failure(ex.Message);
        }
    }

    private async Task<Result<(Area Area, Rol Rol)>> ValidarPuestoAsync(
        int areaId,
        int rolId,
        bool exigirActivos,
        CancellationToken ct)
    {
        var area = await _uow.Areas.GetByIdAsync(areaId, ct);
        if (area is null)
            return Result<(Area, Rol)>.Failure("El área seleccionada no existe.");

        if (exigirActivos && !area.Activo)
            return Result<(Area, Rol)>.Failure("El área seleccionada se encuentra inactiva.");

        var rol = await _uow.Roles.GetByIdAsync(rolId, ct);
        if (rol is null)
            return Result<(Area, Rol)>.Failure("El rol seleccionado no existe.");

        if (exigirActivos && !rol.Activo)
            return Result<(Area, Rol)>.Failure("El rol seleccionado se encuentra inactivo.");

        if (rol.AreaId != area.Id)
            return Result<(Area, Rol)>.Failure("El rol asignado no pertenece al área seleccionada.");

        return Result<(Area, Rol)>.Success((area, rol));
    }

    private static EmpleadoDto MapToDto(Empleado empleado)
        => new(
            empleado.Id,
            empleado.Legajo,
            empleado.Dni,
            empleado.Nombre,
            empleado.Apellido,
            empleado.NombreCompleto,
            empleado.FechaIngreso,
            empleado.AreaId,
            empleado.Area.Nombre,
            empleado.RolId,
            empleado.Rol.Nombre,
            empleado.ObtenerSueldoBase(),
            empleado.Activo);
}
