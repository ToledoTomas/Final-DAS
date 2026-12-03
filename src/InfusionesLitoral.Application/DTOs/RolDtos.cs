namespace InfusionesLitoral.Application.DTOs;

public record RolDto(int Id, string Nombre, int AreaId, string AreaNombre, decimal SueldoBase, bool Activo);

public record CrearRolDto(string Nombre, int AreaId, decimal SueldoBase);

public record ActualizarRolDto(int Id, string Nombre, int AreaId, decimal SueldoBase);
