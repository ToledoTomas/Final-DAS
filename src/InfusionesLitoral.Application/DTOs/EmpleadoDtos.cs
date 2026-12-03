namespace InfusionesLitoral.Application.DTOs;

public record EmpleadoDto(
    int Id,
    int Legajo,
    string Dni,
    string Nombre,
    string Apellido,
    string NombreCompleto,
    DateOnly FechaIngreso,
    int AreaId,
    string AreaNombre,
    int RolId,
    string RolNombre,
    decimal SueldoBase,
    bool Activo);

public record EmpleadoDetalleDto(
    int Id,
    int Legajo,
    string Dni,
    string Nombre,
    string Apellido,
    string NombreCompleto,
    DateOnly FechaIngreso,
    int AreaId,
    string AreaNombre,
    int RolId,
    string RolNombre,
    decimal SueldoBase,
    bool Activo,
    IReadOnlyList<int> ConceptoIds);

public record CrearEmpleadoDto(
    int Legajo,
    string Dni,
    string Nombre,
    string Apellido,
    DateOnly FechaIngreso,
    int AreaId,
    int RolId);

public record ActualizarEmpleadoDto(
    int Id,
    string Dni,
    string Nombre,
    string Apellido,
    DateOnly FechaIngreso,
    int AreaId,
    int RolId);
