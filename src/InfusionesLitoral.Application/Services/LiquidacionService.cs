using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;
using InfusionesLitoral.Domain.Services;

namespace InfusionesLitoral.Application.Services;

public interface ILiquidacionService
{
    Task<IReadOnlyList<EstadoEmpleadoPeriodoDto>> ObtenerEstadoPeriodoAsync(
        int anio,
        int mes,
        CancellationToken ct = default);

    Task<Result<ResultadoLiquidacionLoteDto>> ProcesarLiquidacionAsync(
        ProcesarLiquidacionRequestDto request,
        CancellationToken ct = default);

    Task<IReadOnlyList<LiquidacionResumenDto>> ListarLiquidacionesAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default);

    Task<Result<LiquidacionDetalleCompletoDto>> ObtenerDetalleAsync(
        int liquidacionId,
        CancellationToken ct = default);

    Task<Result> AnularLiquidacionAsync(int liquidacionId, CancellationToken ct = default);
}

public class LiquidacionService : ILiquidacionService
{
    private readonly IUnitOfWork _uow;
    private readonly MotorLiquidacion _motorLiquidacion;

    public LiquidacionService(IUnitOfWork uow, MotorLiquidacion motorLiquidacion)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _motorLiquidacion = motorLiquidacion ?? throw new ArgumentNullException(nameof(motorLiquidacion));
    }

    public async Task<IReadOnlyList<EstadoEmpleadoPeriodoDto>> ObtenerEstadoPeriodoAsync(
        int anio,
        int mes,
        CancellationToken ct = default)
    {
        if (anio is < 2000 or > 2100 || mes is < 1 or > 12)
            return Array.Empty<EstadoEmpleadoPeriodoDto>();

        var empleadosActivos = await _uow.Empleados.GetAllWithDetailsAsync(soloActivos: true, ct: ct);
        if (empleadosActivos.Count == 0)
            return Array.Empty<EstadoEmpleadoPeriodoDto>();

        var empleadosLiquidados = (await _uow.Liquidaciones.GetEmpleadoIdsLiquidadosEnPeriodoAsync(anio, mes, ct))
            .ToHashSet();

        var asistencias = await _uow.Asistencias.GetByEmpleadosYPeriodoAsync(
            empleadosActivos.Select(e => e.Id),
            anio,
            mes,
            ct);

        var asistenciasPorEmpleado = asistencias
            .Where(a => a.Fecha.Year == anio && a.Fecha.Month == mes)
            .GroupBy(a => a.EmpleadoId)
            .ToDictionary(g => g.Key, g => g.Count());

        return empleadosActivos
            .OrderBy(e => e.Legajo)
            .Select(e => new EstadoEmpleadoPeriodoDto(
                e.Id,
                e.Legajo,
                e.NombreCompleto,
                e.Area.Nombre,
                e.Rol.Nombre,
                e.ObtenerSueldoBase(),
                empleadosLiquidados.Contains(e.Id),
                asistenciasPorEmpleado.GetValueOrDefault(e.Id)))
            .ToList();
    }

    public async Task<Result<ResultadoLiquidacionLoteDto>> ProcesarLiquidacionAsync(
        ProcesarLiquidacionRequestDto request,
        CancellationToken ct = default)
    {
        var validacion = ValidarRequest(request);
        if (validacion.Error is not null)
            return Result<ResultadoLiquidacionLoteDto>.Failure(validacion.Error);

        var empleadoIds = validacion.EmpleadoIds!;
        var empleados = await _uow.Empleados.GetByIdsWithDetailsAsync(empleadoIds, ct);
        if (empleados.Count != empleadoIds.Count)
            return Result<ResultadoLiquidacionLoteDto>.Failure("Uno o más empleados seleccionados no existen.");

        var inactivos = empleados.Where(e => !e.Activo).OrderBy(e => e.Legajo).ToList();
        if (inactivos.Count > 0)
        {
            var detalleInactivos = string.Join(", ", inactivos.Select(e => $"{e.NombreCompleto} (Legajo {e.Legajo})"));
            return Result<ResultadoLiquidacionLoteDto>.Failure($"No se pueden liquidar empleados inactivos: {detalleInactivos}.");
        }

        var empleadosOrdenados = empleados.OrderBy(e => e.Legajo).ToList();
        foreach (var emp in empleadosOrdenados)
        {
            if (await _uow.Liquidaciones.ExistsAsync(emp.Id, request.Anio, request.Mes, ct))
            {
                return Result<ResultadoLiquidacionLoteDto>.Failure(
                    $"El empleado {emp.NombreCompleto} (Legajo {emp.Legajo}) ya posee una liquidación para el período {request.Mes:D2}/{request.Anio}.");
            }
        }

        var conceptosGlobales = await _uow.ConceptosSalariales.GetGlobalesActivosAsync(ct);
        var feriados = (await _uow.Feriados.GetAllAsync(request.Anio, ct))
            .Select(f => f.Fecha)
            .ToHashSet();

        var asistenciasPeriodo = (await _uow.Asistencias.GetByEmpleadosYPeriodoAsync(
                empleadoIds,
                request.Anio,
                request.Mes,
                ct))
            .Where(a => a.Fecha.Year == request.Anio && a.Fecha.Month == request.Mes)
            .ToList();

        var asistenciasPorEmpleado = asistenciasPeriodo.ToLookup(a => a.EmpleadoId);
        var advertencias = new List<string>();
        if (asistenciasPeriodo.Count == 0)
        {
            advertencias.Add(
                $"No se encontraron asistencias registradas para el período {request.Mes:D2}/{request.Anio}. " +
                "Las horas extras y los descuentos por demoras se calcularon en $0.");
        }

        var empleadosPorId = empleadosOrdenados.ToDictionary(e => e.Id);
        var fechaLiquidacion = DateTime.Now;
        var nuevasLiquidaciones = new List<Liquidacion>(empleadosOrdenados.Count);

        await _uow.BeginTransactionAsync(ct);
        try
        {
            foreach (var empleado in empleadosOrdenados)
            {
                var liquidacion = _motorLiquidacion.Calcular(
                    empleado,
                    request.Anio,
                    request.Mes,
                    conceptosGlobales,
                    asistenciasPorEmpleado[empleado.Id],
                    feriados,
                    fechaLiquidacion);

                nuevasLiquidaciones.Add(liquidacion);
            }

            await _uow.Liquidaciones.AddRangeAsync(nuevasLiquidaciones, ct);
            await _uow.SaveChangesAsync(ct);
            await _uow.CommitTransactionAsync(ct);
        }
        catch (OperationCanceledException)
        {
            await _uow.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
        catch (DomainException ex)
        {
            await _uow.RollbackTransactionAsync(CancellationToken.None);
            return Result<ResultadoLiquidacionLoteDto>.Failure(ex.Message);
        }
        catch (Exception ex)
        {
            await _uow.RollbackTransactionAsync(CancellationToken.None);
            return Result<ResultadoLiquidacionLoteDto>.Failure($"No se pudo completar la liquidación del período: {ex.Message}");
        }

        var resumenes = nuevasLiquidaciones
            .Select(l => MapToResumenDto(l, l.Empleado ?? empleadosPorId.GetValueOrDefault(l.EmpleadoId)))
            .ToList();

        return Result<ResultadoLiquidacionLoteDto>.Success(
            new ResultadoLiquidacionLoteDto(resumenes.Count, resumenes, advertencias));
    }

    public async Task<IReadOnlyList<LiquidacionResumenDto>> ListarLiquidacionesAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default)
    {
        var liquidaciones = await _uow.Liquidaciones.GetAllAsync(anio, mes, empleadoId, ct);
        if (liquidaciones.Count == 0)
            return Array.Empty<LiquidacionResumenDto>();

        var empleadosPorId = await CargarEmpleadosFaltantesAsync(liquidaciones, ct);

        return liquidaciones
            .Select(l => (Liquidacion: l, Empleado: l.Empleado ?? empleadosPorId.GetValueOrDefault(l.EmpleadoId)))
            .OrderByDescending(x => x.Liquidacion.Anio)
            .ThenByDescending(x => x.Liquidacion.Mes)
            .ThenBy(x => x.Empleado?.Legajo ?? x.Liquidacion.EmpleadoId)
            .Select(x => MapToResumenDto(x.Liquidacion, x.Empleado))
            .ToList();
    }

    public async Task<Result<LiquidacionDetalleCompletoDto>> ObtenerDetalleAsync(
        int liquidacionId,
        CancellationToken ct = default)
    {
        if (liquidacionId <= 0)
            return Result<LiquidacionDetalleCompletoDto>.Failure("No se encontró la liquidación especificada.");

        var liquidacion = await _uow.Liquidaciones.GetByIdWithDetallesAsync(liquidacionId, ct);
        if (liquidacion is null)
            return Result<LiquidacionDetalleCompletoDto>.Failure("No se encontró la liquidación especificada.");

        var empleado = liquidacion.Empleado ?? await _uow.Empleados.GetByIdWithDetailsAsync(liquidacion.EmpleadoId, ct);

        var detalles = liquidacion.Detalles
            .Select(d => new LiquidacionDetalleLineaDto(
                d.Id,
                d.Descripcion,
                d.Categoria,
                d.Cantidad,
                d.ValorUnitario,
                d.Importe,
                d.ConceptoSalarialId))
            .ToList();

        return Result<LiquidacionDetalleCompletoDto>.Success(new LiquidacionDetalleCompletoDto(
            liquidacion.Id,
            liquidacion.EmpleadoId,
            empleado?.Legajo ?? 0,
            empleado?.Dni ?? string.Empty,
            empleado?.NombreCompleto ?? string.Empty,
            liquidacion.Anio,
            liquidacion.Mes,
            liquidacion.FechaLiquidacion,
            liquidacion.AreaNombre,
            liquidacion.RolNombre,
            liquidacion.SueldoBase,
            liquidacion.TotalAdicionales,
            liquidacion.TotalHorasExtras,
            liquidacion.TotalDeducciones,
            liquidacion.TotalDescuentosDemoras,
            liquidacion.SueldoNeto,
            detalles));
    }

    public async Task<Result> AnularLiquidacionAsync(int liquidacionId, CancellationToken ct = default)
    {
        if (liquidacionId <= 0)
            return Result.Failure("No se encontró la liquidación especificada.");

        var liquidacion = await _uow.Liquidaciones.GetByIdWithDetallesAsync(liquidacionId, ct);
        if (liquidacion is null)
            return Result.Failure("No se encontró la liquidación especificada.");

        _uow.Liquidaciones.Delete(liquidacion);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    private static (string? Error, List<int>? EmpleadoIds) ValidarRequest(ProcesarLiquidacionRequestDto? request)
    {
        if (request is null)
            return ("Los datos de la liquidación son obligatorios.", null);

        if (request.Anio is < 2000 or > 2100)
            return ("El año de liquidación debe estar entre 2000 y 2100.", null);

        if (request.Mes is < 1 or > 12)
            return ("El mes de liquidación debe estar entre 1 y 12.", null);

        if (request.EmpleadoIds is null)
            return ("Debe seleccionar al menos un empleado para liquidar.", null);

        var idsUnicos = request.EmpleadoIds.Distinct().ToList();
        if (idsUnicos.Count == 0)
            return ("Debe seleccionar al menos un empleado para liquidar.", null);

        if (idsUnicos.Any(id => id <= 0))
            return ("Los identificadores de empleados deben ser positivos.", null);

        return (null, idsUnicos);
    }

    private async Task<Dictionary<int, Empleado>> CargarEmpleadosFaltantesAsync(
        IEnumerable<Liquidacion> liquidaciones,
        CancellationToken ct)
    {
        var idsFaltantes = liquidaciones
            .Where(l => l.Empleado is null)
            .Select(l => l.EmpleadoId)
            .Distinct()
            .ToList();

        if (idsFaltantes.Count == 0)
            return new Dictionary<int, Empleado>();

        var empleados = await _uow.Empleados.GetByIdsWithDetailsAsync(idsFaltantes, ct);
        return empleados.ToDictionary(e => e.Id);
    }

    private static LiquidacionResumenDto MapToResumenDto(Liquidacion liquidacion, Empleado? empleado)
        => new(
            liquidacion.Id,
            liquidacion.EmpleadoId,
            empleado?.Legajo ?? 0,
            empleado?.NombreCompleto ?? string.Empty,
            liquidacion.Anio,
            liquidacion.Mes,
            liquidacion.FechaLiquidacion,
            liquidacion.AreaNombre,
            liquidacion.RolNombre,
            liquidacion.SueldoBase,
            liquidacion.TotalAdicionales,
            liquidacion.TotalHorasExtras,
            liquidacion.TotalDeducciones,
            liquidacion.TotalDescuentosDemoras,
            liquidacion.SueldoNeto);
}
