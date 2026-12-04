using System.Text.RegularExpressions;
using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Representa un empleado de la empresa cuyo sueldo base proviene del rol asignado.
/// </summary>
public partial class Empleado
{
    [GeneratedRegex(@"^\d{7,9}$")]
    private static partial Regex DniRegex();

    public int Id { get; private set; }
    public int Legajo { get; private set; }
    public string Dni { get; private set; } = string.Empty;
    public string Nombre { get; private set; } = string.Empty;
    public string Apellido { get; private set; } = string.Empty;
    public string NombreCompleto => $"{Nombre} {Apellido}";
    public DateOnly FechaIngreso { get; private set; }
    public int AreaId { get; private set; }
    public Area Area { get; private set; } = null!;
    public int RolId { get; private set; }
    public Rol Rol { get; private set; } = null!;
    public bool Activo { get; private set; }
    public ICollection<EmpleadoConcepto> ConceptosAsignados { get; private set; } = new List<EmpleadoConcepto>();

    protected Empleado()
    {
    }

    public Empleado(
        int legajo,
        string dni,
        string nombre,
        string apellido,
        DateOnly fechaIngreso,
        Area area,
        Rol rol)
    {
        Legajo = DomainGuard.RequirePositive(legajo, "El legajo debe ser un número positivo.");
        ActualizarDatosPersonales(dni, nombre, apellido, fechaIngreso);
        AsignarPuesto(area, rol);
        Activo = true;
    }

    public void ActualizarDatosPersonales(string dni, string nombre, string apellido, DateOnly fechaIngreso)
    {
        var dniNormalizado = DomainGuard.RequireNotBlank(dni, "El DNI es obligatorio.");
        if (!DniRegex().IsMatch(dniNormalizado))
            throw new DomainException("El DNI debe contener entre 7 y 9 dígitos numéricos.");

        var nombreNormalizado = DomainGuard.RequireNotBlank(
            nombre,
            "El nombre del empleado es obligatorio.",
            100,
            "El nombre del empleado no puede superar los 100 caracteres.");
        var apellidoNormalizado = DomainGuard.RequireNotBlank(
            apellido,
            "El apellido del empleado es obligatorio.",
            100,
            "El apellido del empleado no puede superar los 100 caracteres.");

        if (fechaIngreso > DateOnly.FromDateTime(DateTime.Today))
            throw new DomainException("La fecha de ingreso no puede ser futura.");

        Dni = dniNormalizado;
        Nombre = nombreNormalizado;
        Apellido = apellidoNormalizado;
        FechaIngreso = fechaIngreso;
    }

    public void AsignarPuesto(Area area, Rol rol)
    {
        if (area is null)
            throw new DomainException("El área es obligatoria.");

        if (rol is null)
            throw new DomainException("El rol es obligatorio.");

        // Si ambos ya tienen Id persistido, valida por clave; en memoria sin persistir, valida por referencia de instancia.
        bool perteneceAlArea = area.Id > 0 && rol.AreaId > 0
            ? rol.AreaId == area.Id
            : ReferenceEquals(rol.Area, area);

        if (!perteneceAlArea)
            throw new DomainException("El rol asignado no pertenece al área seleccionada.");

        Area = area;
        AreaId = area.Id;
        Rol = rol;
        RolId = rol.Id;
    }

    public void Activar() => Activo = true;

    public void Desactivar() => Activo = false;

    public decimal ObtenerSueldoBase()
        => Rol?.SueldoBase ?? throw new DomainException("El empleado no tiene el rol cargado.");

    public void AgregarConcepto(ConceptoSalarial concepto)
    {
        if (concepto is null)
            throw new DomainException("El concepto salarial no puede ser nulo.");

        bool yaAsignado = ConceptosAsignados.Any(ec =>
            (concepto.Id > 0 && ec.ConceptoSalarialId == concepto.Id) ||
            ReferenceEquals(ec.ConceptoSalarial, concepto));

        if (!yaAsignado)
            ConceptosAsignados.Add(new EmpleadoConcepto(this, concepto));
    }

    public void ReemplazarConceptos(IEnumerable<int> conceptoIds)
    {
        if (conceptoIds is null)
            throw new DomainException("La lista de conceptos no puede ser nula.");

        var idsUnicos = conceptoIds
            .Select(id => DomainGuard.RequirePositive(id, "El identificador de concepto salarial debe ser positivo."))
            .Distinct()
            .ToList();

        ConceptosAsignados.Clear();
        foreach (var conceptoId in idsUnicos)
            ConceptosAsignados.Add(new EmpleadoConcepto(this, conceptoId));
    }
}
