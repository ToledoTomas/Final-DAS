using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Domain.Services;

public sealed record ResultadoDemoras(int DiasConDemora, decimal ValorDescuentoDiario, decimal TotalDescuento);

/// <summary>
/// Estrategia GoF para calcular descuentos por llegadas tarde en un período.
/// </summary>
public interface ICalculadoraDemoras
{
    ResultadoDemoras Calcular(decimal sueldoBase, IEnumerable<Asistencia> asistencias, IReadOnlySet<DateOnly> feriados);
}
