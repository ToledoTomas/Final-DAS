using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Application.Services;

public interface IImportacionExcelService
{
    Task<Result<ResultadoImportacionDto>> ImportarAsync(
        string rutaArchivo,
        bool importarEmpleados,
        bool importarAsistencias,
        CancellationToken ct = default);

    Task<IReadOnlyList<AsistenciaListadoDto>> ListarAsistenciasAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default);
}

public class ImportacionExcelService : IImportacionExcelService
{
    private readonly IUnitOfWork _uow;
    private readonly IExcelImportReader _excelImportReader;

    public ImportacionExcelService(IUnitOfWork uow, IExcelImportReader excelImportReader)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
        _excelImportReader = excelImportReader ?? throw new ArgumentNullException(nameof(excelImportReader));
    }

    public async Task<Result<ResultadoImportacionDto>> ImportarAsync(
        string rutaArchivo,
        bool importarEmpleados,
        bool importarAsistencias,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rutaArchivo))
            return Result<ResultadoImportacionDto>.Failure("Debe seleccionar la ruta del archivo Excel.");

        if (!importarEmpleados && !importarAsistencias)
            return Result<ResultadoImportacionDto>.Failure("Debe seleccionar al menos una opción para importar (Empleados o Asistencias).");

        ExcelImportData data;
        try
        {
            data = _excelImportReader.LeerArchivo(rutaArchivo.Trim(), importarEmpleados, importarAsistencias);
        }
        catch (Exception ex)
        {
            return Result<ResultadoImportacionDto>.Failure($"No se pudo leer el archivo Excel: {ex.Message}");
        }

        if (data is null)
            return Result<ResultadoImportacionDto>.Failure("No se pudieron leer datos del archivo Excel.");

        if (data.Empleados.Count == 0 && data.Asistencias.Count == 0 && data.ErroresLectura.Count > 0)
            return Result<ResultadoImportacionDto>.Failure(string.Join(Environment.NewLine, data.ErroresLectura));

        var errores = new List<string>(data.ErroresLectura);
        var advertencias = new List<string>();

        if (importarEmpleados && data.Empleados.Count == 0 && data.ErroresLectura.Count == 0)
            advertencias.Add("La hoja de Empleados no contiene filas de datos para importar.");

        if (importarAsistencias && data.Asistencias.Count == 0 && data.ErroresLectura.Count == 0)
            advertencias.Add("La hoja de Ingreso (Asistencias) no contiene filas de datos para importar.");

        int empleadosImportados = 0;
        int empleadosOmitidos = 0;
        int asistenciasImportadas = 0;
        int asistenciasOmitidas = 0;

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var empleadosExistentes = await _uow.Empleados.GetAllWithDetailsAsync(soloActivos: false, ct: ct);
            var empleadosPorLegajo = empleadosExistentes.ToDictionary(e => e.Legajo);

            if (importarEmpleados && data.Empleados.Count > 0)
            {
                (empleadosImportados, empleadosOmitidos) = await ProcesarEmpleadosAsync(
                    data.Empleados,
                    empleadosPorLegajo,
                    errores,
                    ct);
            }

            if (importarAsistencias && data.Asistencias.Count > 0)
            {
                (asistenciasImportadas, asistenciasOmitidas) = await ProcesarAsistenciasAsync(
                    data.Asistencias,
                    empleadosPorLegajo,
                    errores,
                    ct);
            }

            await _uow.CommitTransactionAsync(ct);
        }
        catch (OperationCanceledException)
        {
            await _uow.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            await _uow.RollbackTransactionAsync(CancellationToken.None);
            return Result<ResultadoImportacionDto>.Failure($"Error al persistir los datos importados: {ex.Message}");
        }

        return Result<ResultadoImportacionDto>.Success(new ResultadoImportacionDto(
            empleadosImportados,
            empleadosOmitidos,
            asistenciasImportadas,
            asistenciasOmitidas,
            errores,
            advertencias));
    }

    public async Task<IReadOnlyList<AsistenciaListadoDto>> ListarAsistenciasAsync(
        int? anio = null,
        int? mes = null,
        int? empleadoId = null,
        CancellationToken ct = default)
    {
        var asistencias = await _uow.Asistencias.GetByPeriodoAsync(anio, mes, empleadoId, ct);
        if (asistencias.Count == 0)
            return Array.Empty<AsistenciaListadoDto>();

        var empleadosPorId = await CargarEmpleadosFaltantesAsync(asistencias, ct);

        return asistencias
            .Select(a => (Asistencia: a, Empleado: a.Empleado ?? empleadosPorId.GetValueOrDefault(a.EmpleadoId)))
            .OrderBy(x => x.Asistencia.Fecha)
            .ThenBy(x => x.Empleado?.Legajo ?? x.Asistencia.EmpleadoId)
            .Select(x => new AsistenciaListadoDto(
                x.Asistencia.Id,
                x.Asistencia.EmpleadoId,
                x.Empleado?.Legajo ?? 0,
                x.Empleado?.NombreCompleto ?? string.Empty,
                x.Asistencia.Fecha,
                x.Asistencia.HoraEntrada,
                x.Asistencia.HoraSalida))
            .ToList();
    }

    private async Task<(int Importados, int Omitidos)> ProcesarEmpleadosAsync(
        IReadOnlyList<ExcelEmpleadoRow> filas,
        Dictionary<int, Empleado> empleadosPorLegajo,
        List<string> errores,
        CancellationToken ct)
    {
        var areas = await _uow.Areas.GetAllAsync(soloActivas: false, ct);
        var areasPorNombre = areas
            .GroupBy(a => TextNormalizer.Normalize(a.Nombre))
            .ToDictionary(g => g.Key, g => g.First());

        var roles = await _uow.Roles.GetAllAsync(areaId: null, soloActivos: false, ct);
        var rolesPorArea = roles
            .GroupBy(r => r.AreaId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(r => TextNormalizer.Normalize(r.Nombre))
                    .ToDictionary(rg => rg.Key, rg => rg.First()));

        var legajosEnBd = empleadosPorLegajo.Keys.ToHashSet();
        var dnisUsados = empleadosPorLegajo.Values
            .Select(e => e.Dni.Trim())
            .ToHashSet(StringComparer.Ordinal);
        var legajosEnArchivo = new HashSet<int>();

        var nuevosEmpleados = new List<Empleado>();
        int omitidos = 0;

        foreach (var fila in filas)
        {
            if (fila.Legajo <= 0)
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: el legajo debe ser un número positivo.");
                continue;
            }

            if (!legajosEnArchivo.Add(fila.Legajo))
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: el legajo {fila.Legajo} está duplicado dentro del archivo.");
                continue;
            }

            if (legajosEnBd.Contains(fila.Legajo))
            {
                omitidos++;
                continue;
            }

            var areaNorm = TextNormalizer.Normalize(fila.AreaNombre);
            if (!areasPorNombre.TryGetValue(areaNorm, out var area))
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: no existe el área '{fila.AreaNombre}'.");
                continue;
            }

            if (!area.Activo)
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: el área '{area.Nombre}' se encuentra inactiva.");
                continue;
            }

            var rolNorm = TextNormalizer.Normalize(fila.RolNombre);
            if (!rolesPorArea.TryGetValue(area.Id, out var rolesDelArea) || !rolesDelArea.TryGetValue(rolNorm, out var rol))
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: no existe el rol '{fila.RolNombre}' en el área '{area.Nombre}'.");
                continue;
            }

            if (!rol.Activo)
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: el rol '{rol.Nombre}' del área '{area.Nombre}' se encuentra inactivo.");
                continue;
            }

            var dniNormalizado = (fila.Dni ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(dniNormalizado) && dnisUsados.Contains(dniNormalizado))
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: ya existe un empleado registrado con el DNI '{dniNormalizado}'.");
                continue;
            }

            try
            {
                var empleado = new Empleado(
                    fila.Legajo,
                    dniNormalizado,
                    fila.Nombre,
                    fila.Apellido,
                    fila.FechaIngreso,
                    area,
                    rol);

                await _uow.Empleados.AddAsync(empleado, ct);
                nuevosEmpleados.Add(empleado);
                dnisUsados.Add(empleado.Dni);
            }
            catch (DomainException ex)
            {
                errores.Add($"Hoja Empleados, fila {fila.NumeroFila}: {ex.Message}");
            }
        }

        if (nuevosEmpleados.Count > 0)
        {
            await _uow.SaveChangesAsync(ct);
            foreach (var empleado in nuevosEmpleados)
                empleadosPorLegajo[empleado.Legajo] = empleado;
        }

        return (nuevosEmpleados.Count, omitidos);
    }

    private async Task<(int Importadas, int Omitidas)> ProcesarAsistenciasAsync(
        IReadOnlyList<ExcelAsistenciaRow> filas,
        IReadOnlyDictionary<int, Empleado> empleadosPorLegajo,
        List<string> errores,
        CancellationToken ct)
    {
        var asistenciasEnLote = new HashSet<(int EmpleadoId, DateOnly Fecha)>();
        var nuevasAsistencias = new List<Asistencia>();
        int omitidas = 0;

        foreach (var fila in filas)
        {
            if (fila.Legajo <= 0 || !empleadosPorLegajo.TryGetValue(fila.Legajo, out var empleado))
            {
                errores.Add($"Hoja Ingreso, fila {fila.NumeroFila}: no existe un empleado con el legajo {fila.Legajo}.");
                continue;
            }

            if (fila.HoraSalida <= fila.HoraEntrada)
            {
                errores.Add(
                    $"Hoja Ingreso, fila {fila.NumeroFila}: la hora de salida ({fila.HoraSalida:HH:mm}) " +
                    $"debe ser posterior a la hora de entrada ({fila.HoraEntrada:HH:mm}).");
                continue;
            }

            if (!asistenciasEnLote.Add((empleado.Id, fila.Fecha)) ||
                await _uow.Asistencias.ExistsAsync(empleado.Id, fila.Fecha, ct))
            {
                omitidas++;
                continue;
            }

            try
            {
                var asistencia = new Asistencia(empleado.Id, fila.Fecha, fila.HoraEntrada, fila.HoraSalida);
                nuevasAsistencias.Add(asistencia);
            }
            catch (DomainException ex)
            {
                errores.Add($"Hoja Ingreso, fila {fila.NumeroFila}: {ex.Message}");
            }
        }

        if (nuevasAsistencias.Count > 0)
        {
            await _uow.Asistencias.AddRangeAsync(nuevasAsistencias, ct);
            await _uow.SaveChangesAsync(ct);
        }

        return (nuevasAsistencias.Count, omitidas);
    }

    private async Task<Dictionary<int, Empleado>> CargarEmpleadosFaltantesAsync(
        IEnumerable<Asistencia> asistencias,
        CancellationToken ct)
    {
        var idsFaltantes = asistencias
            .Where(a => a.Empleado is null)
            .Select(a => a.EmpleadoId)
            .Distinct()
            .ToList();

        if (idsFaltantes.Count == 0)
            return new Dictionary<int, Empleado>();

        var empleados = await _uow.Empleados.GetByIdsWithDetailsAsync(idsFaltantes, ct);
        return empleados.ToDictionary(e => e.Id);
    }
}
