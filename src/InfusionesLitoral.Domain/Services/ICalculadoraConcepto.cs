using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;

namespace InfusionesLitoral.Domain.Services;

/// <summary>
/// Estrategia GoF para calcular el importe de un concepto salarial según su tipo de cálculo.
/// </summary>
public interface ICalculadoraConcepto
{
    TipoCalculoConcepto TipoSoportado { get; }
    decimal Calcular(decimal sueldoBase, ConceptoSalarial concepto);
}
