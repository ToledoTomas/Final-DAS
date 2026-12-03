using InfusionesLitoral.Domain.Common;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Representa un área funcional de la empresa.
/// </summary>
public class Area
{
    private readonly List<Rol> _roles = new();

    public int Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public bool Activo { get; private set; }
    public IReadOnlyCollection<Rol> Roles => _roles.AsReadOnly();

    protected Area()
    {
    }

    public Area(string nombre)
    {
        ActualizarNombre(nombre);
        Activo = true;
    }

    public void ActualizarNombre(string nombre)
    {
        Nombre = DomainGuard.RequireNotBlank(
            nombre,
            "El nombre del área es obligatorio.",
            100,
            "El nombre del área no puede superar los 100 caracteres.");
    }

    public void Activar() => Activo = true;

    public void Desactivar() => Activo = false;
}
