namespace InfusionesLitoral.Application.DTOs;

public record AsistenciaListadoDto(
    int Id,
    int EmpleadoId,
    int Legajo,
    string EmpleadoNombreCompleto,
    DateOnly Fecha,
    TimeOnly HoraEntrada,
    TimeOnly HoraSalida);
