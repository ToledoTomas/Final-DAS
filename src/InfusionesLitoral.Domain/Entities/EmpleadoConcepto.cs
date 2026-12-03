using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Asociación entre un empleado y un concepto salarial específico asignado.
/// </summary>
public class EmpleadoConcepto
{
    public int EmpleadoId { get; private set; }
    public Empleado? Empleado { get; private set; }
    public int ConceptoSalarialId { get; private set; }
    public ConceptoSalarial? ConceptoSalarial { get; private set; }

    protected EmpleadoConcepto()
    {
    }

    public EmpleadoConcepto(int empleadoId, int conceptoSalarialId)
    {
        EmpleadoId = DomainGuard.RequirePositive(empleadoId, "El identificador del empleado debe ser positivo.");
        ConceptoSalarialId = DomainGuard.RequirePositive(conceptoSalarialId, "El identificador del concepto salarial debe ser positivo.");
    }

    public EmpleadoConcepto(Empleado empleado, ConceptoSalarial concepto)
    {
        Empleado = empleado ?? throw new DomainException("El empleado es obligatorio.");
        ConceptoSalarial = concepto ?? throw new DomainException("El concepto salarial es obligatorio.");
        EmpleadoId = empleado.Id;
        ConceptoSalarialId = concepto.Id;
    }

    internal EmpleadoConcepto(Empleado empleado, int conceptoSalarialId)
    {
        Empleado = empleado ?? throw new DomainException("El empleado es obligatorio.");
        EmpleadoId = empleado.Id;
        ConceptoSalarialId = DomainGuard.RequirePositive(conceptoSalarialId, "El identificador del concepto salarial debe ser positivo.");
    }
}
