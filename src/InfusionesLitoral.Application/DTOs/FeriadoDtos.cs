namespace InfusionesLitoral.Application.DTOs;

public record FeriadoDto(int Id, DateOnly Fecha, string Descripcion);

public record CrearFeriadoDto(DateOnly Fecha, string Descripcion);
