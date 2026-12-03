using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Services;

/// <summary>
/// Calcula descuentos por demora (>= 08:15 en días hábiles no feriados) aplicando el 10% del sueldo diario.
/// </summary>
public class CalculadoraDemorasEstandar : ICalculadoraDemoras
{
    private static readonly TimeOnly HoraLimiteDemora = new(8, 15);

    public ResultadoDemoras Calcular(
        decimal sueldoBase,
        IEnumerable<Asistencia> asistencias,
        IReadOnlySet<DateOnly> feriados)
    {
        DomainGuard.RequirePositive(sueldoBase, "El sueldo base debe ser mayor a cero.");
        if (asistencias is null)
            throw new DomainException("La colección de asistencias es obligatoria.");
        if (feriados is null)
            throw new DomainException("El conjunto de feriados es obligatorio.");

        int diasConDemora = 0;
        foreach (var asistencia in asistencias)
        {
            if (asistencia is null)
                throw new DomainException("La colección de asistencias no puede contener elementos nulos.");

            if (DomainGuard.EsDiaHabil(asistencia.Fecha, feriados) && asistencia.HoraEntrada >= HoraLimiteDemora)
                diasConDemora++;
        }

        decimal descuentoDiarioExacto = (sueldoBase / 30m) * 0.10m;
        decimal valorDiario = DomainGuard.Redondear(descuentoDiarioExacto);
        decimal total = DomainGuard.Redondear(diasConDemora * descuentoDiarioExacto);

        return new ResultadoDemoras(diasConDemora, valorDiario, total);
    }
}
