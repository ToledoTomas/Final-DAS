using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Representa un rol o puesto laboral asociado a un área y con un sueldo base definido.
/// </summary>
public class Rol
{
    public int Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public int AreaId { get; private set; }
    public Area? Area { get; private set; }
    public decimal SueldoBase { get; private set; }
    public bool Activo { get; private set; }

    protected Rol()
    {
    }

    public Rol(string nombre, int areaId, decimal sueldoBase)
    {
        AreaId = DomainGuard.RequirePositive(areaId, "El identificador del área debe ser positivo.");
        Actualizar(nombre, sueldoBase);
        Activo = true;
    }

    public Rol(string nombre, Area area, decimal sueldoBase)
    {
        if (area is null)
            throw new DomainException("El área asociada al rol es obligatoria.");

        Area = area;
        AreaId = area.Id;
        Actualizar(nombre, sueldoBase);
        Activo = true;
    }

    public void Actualizar(string nombre, decimal sueldoBase)
    {
        Nombre = DomainGuard.RequireNotBlank(
            nombre,
            "El nombre del rol es obligatorio.",
            100,
            "El nombre del rol no puede superar los 100 caracteres.");
        SueldoBase = DomainGuard.RequirePositive(sueldoBase, "El sueldo base debe ser mayor a cero.");
    }

    public void CambiarArea(int nuevoAreaId)
    {
        AreaId = DomainGuard.RequirePositive(nuevoAreaId, "El identificador del área debe ser positivo.");
        if (Area is not null && Area.Id != nuevoAreaId)
            Area = null;
    }

    public void Activar() => Activo = true;

    public void Desactivar() => Activo = false;
}
