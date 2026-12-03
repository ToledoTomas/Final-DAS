namespace InfusionesLitoral.Application.DTOs;

public record AreaDto(int Id, string Nombre, bool Activo);

public record CrearAreaDto(string Nombre);

public record ActualizarAreaDto(int Id, string Nombre);
