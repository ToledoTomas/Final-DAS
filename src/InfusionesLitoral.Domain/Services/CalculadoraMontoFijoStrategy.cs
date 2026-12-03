using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Services;

/// <summary>
/// Estrategia para conceptos salariales de monto fijo.
/// </summary>
public class CalculadoraMontoFijoStrategy : ICalculadoraConcepto
{
    public TipoCalculoConcepto TipoSoportado => TipoCalculoConcepto.MontoFijo;

    public decimal Calcular(decimal sueldoBase, ConceptoSalarial concepto)
    {
        DomainGuard.RequireNonNegative(sueldoBase, "El sueldo base no puede ser negativo.");
        if (concepto is null)
            throw new DomainException("El concepto salarial es obligatorio.");

        if (concepto.TipoCalculo != TipoSoportado)
            throw new DomainException($"La estrategia {nameof(CalculadoraMontoFijoStrategy)} no soporta el tipo '{concepto.TipoCalculo}'.");

        return DomainGuard.Redondear(concepto.Valor);
    }
}
