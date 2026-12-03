using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Representa un concepto salarial adicional o de deducción aplicable a las liquidaciones.
/// </summary>
public class ConceptoSalarial
{
    public int Id { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public TipoConcepto Tipo { get; private set; }
    public TipoCalculoConcepto TipoCalculo { get; private set; }
    public decimal Valor { get; private set; }
    public bool EsGlobal { get; private set; }
    public bool Activo { get; private set; }

    protected ConceptoSalarial()
    {
    }

    public ConceptoSalarial(
        string nombre,
        TipoConcepto tipo,
        TipoCalculoConcepto tipoCalculo,
        decimal valor,
        bool esGlobal)
    {
        Actualizar(nombre, tipo, tipoCalculo, valor, esGlobal);
        Activo = true;
    }

    public void Actualizar(
        string nombre,
        TipoConcepto tipo,
        TipoCalculoConcepto tipoCalculo,
        decimal valor,
        bool esGlobal)
    {
        var nombreNormalizado = DomainGuard.RequireNotBlank(
            nombre,
            "El nombre del concepto salarial es obligatorio.",
            120,
            "El nombre del concepto salarial no puede superar los 120 caracteres.");

        if (!Enum.IsDefined(tipo))
            throw new DomainException("El tipo de concepto salarial no es válido.");

        if (!Enum.IsDefined(tipoCalculo))
            throw new DomainException("El tipo de cálculo del concepto salarial no es válido.");

        DomainGuard.RequirePositive(valor, "El valor del concepto salarial debe ser mayor a cero.");

        if (tipoCalculo == TipoCalculoConcepto.Porcentaje && valor > 100m)
            throw new DomainException("Un concepto porcentual no puede superar el 100%.");

        Nombre = nombreNormalizado;
        Tipo = tipo;
        TipoCalculo = tipoCalculo;
        Valor = valor;
        EsGlobal = esGlobal;
    }

    public void Activar() => Activo = true;

    public void Desactivar() => Activo = false;
}
