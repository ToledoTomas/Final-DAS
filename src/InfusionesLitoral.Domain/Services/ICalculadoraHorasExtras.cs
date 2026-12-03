using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Domain.Services;

public sealed record ResultadoHorasExtras(
    decimal Horas50,
    decimal ValorHora50,
    decimal Total50,
    decimal Horas100,
    decimal ValorHora100,
    decimal Total100);

/// <summary>
/// Estrategia GoF para calcular horas extras al 50% y 100% en un período.
/// </summary>
public interface ICalculadoraHorasExtras
{
    ResultadoHorasExtras Calcular(decimal sueldoBase, IEnumerable<Asistencia> asistencias, IReadOnlySet<DateOnly> feriados);
}
