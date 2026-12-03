using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Services;

/// <summary>
/// Calcula horas extras al 50% (días hábiles después de las 17:00) y al 100% (fines de semana y feriados).
/// </summary>
public class CalculadoraHorasExtrasEstandar : ICalculadoraHorasExtras
{
    private static readonly TimeOnly FinJornadaNormal = new(17, 0);

    public ResultadoHorasExtras Calcular(
        decimal sueldoBase,
        IEnumerable<Asistencia> asistencias,
        IReadOnlySet<DateOnly> feriados)
    {
        DomainGuard.RequirePositive(sueldoBase, "El sueldo base debe ser mayor a cero.");
        if (asistencias is null)
            throw new DomainException("La colección de asistencias es obligatoria.");
        if (feriados is null)
            throw new DomainException("El conjunto de feriados es obligatorio.");

        long ticks50 = 0;
        long ticks100 = 0;

        foreach (var asistencia in asistencias)
        {
            if (asistencia is null)
                throw new DomainException("La colección de asistencias no puede contener elementos nulos.");

            if (!DomainGuard.EsDiaHabil(asistencia.Fecha, feriados))
            {
                ticks100 += (asistencia.HoraSalida - asistencia.HoraEntrada).Ticks;
            }
            else if (asistencia.HoraSalida > FinJornadaNormal)
            {
                var inicio = asistencia.HoraEntrada > FinJornadaNormal
                    ? asistencia.HoraEntrada
                    : FinJornadaNormal;
                ticks50 += (asistencia.HoraSalida - inicio).Ticks;
            }
        }

        decimal valorHoraNormal = sueldoBase / 200m;
        decimal horas50Exactas = ticks50 / (decimal)TimeSpan.TicksPerHour;
        decimal horas100Exactas = ticks100 / (decimal)TimeSpan.TicksPerHour;

        decimal valorHora50 = DomainGuard.Redondear(valorHoraNormal * 1.5m);
        decimal valorHora100 = DomainGuard.Redondear(valorHoraNormal * 2.0m);
        decimal total50 = DomainGuard.Redondear(horas50Exactas * valorHoraNormal * 1.5m);
        decimal total100 = DomainGuard.Redondear(horas100Exactas * valorHoraNormal * 2.0m);

        return new ResultadoHorasExtras(
            Horas50: DomainGuard.Redondear(horas50Exactas),
            ValorHora50: valorHora50,
            Total50: total50,
            Horas100: DomainGuard.Redondear(horas100Exactas),
            ValorHora100: valorHora100,
            Total100: total100);
    }
}
