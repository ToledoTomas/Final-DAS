using InfusionesLitoral.Domain.Common;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Representa un día feriado reconocido para el cálculo de horas trabajadas.
/// </summary>
public class Feriado
{
    public int Id { get; private set; }
    public DateOnly Fecha { get; private set; }
    public string Descripcion { get; private set; } = string.Empty;

    protected Feriado()
    {
    }

    public Feriado(DateOnly fecha, string descripcion)
    {
        Fecha = fecha;
        ActualizarDescripcion(descripcion);
    }

    public void ActualizarDescripcion(string descripcion)
    {
        Descripcion = DomainGuard.RequireNotBlank(
            descripcion,
            "La descripción del feriado es obligatoria.",
            150,
            "La descripción del feriado no puede superar los 150 caracteres.");
    }
}
