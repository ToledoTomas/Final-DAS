namespace InfusionesLitoral.Application.DTOs;

public record ExcelEmpleadoRow(
    int NumeroFila,
    int Legajo,
    string Dni,
    string Nombre,
    string Apellido,
    DateOnly FechaIngreso,
    string AreaNombre,
    string RolNombre);

public record ExcelAsistenciaRow(
    int NumeroFila,
    int Legajo,
    DateOnly Fecha,
    TimeOnly HoraEntrada,
    TimeOnly HoraSalida);

public record ExcelImportData(
    IReadOnlyList<ExcelEmpleadoRow> Empleados,
    IReadOnlyList<ExcelAsistenciaRow> Asistencias,
    IReadOnlyList<string> ErroresLectura);

public record ResultadoImportacionDto(
    int EmpleadosImportados,
    int EmpleadosOmitidos,
    int AsistenciasImportadas,
    int AsistenciasOmitidas,
    IReadOnlyList<string> Errores,
    IReadOnlyList<string> Advertencias);
