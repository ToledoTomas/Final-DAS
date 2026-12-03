using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Registro diario de asistencia con horario de entrada y salida de un empleado.
/// </summary>
public class Asistencia
{
    public int Id { get; private set; }
    public int EmpleadoId { get; private set; }
    public Empleado? Empleado { get; private set; }
    public DateOnly Fecha { get; private set; }
    public TimeOnly HoraEntrada { get; private set; }
    public TimeOnly HoraSalida { get; private set; }

    protected Asistencia()
    {
    }

    public Asistencia(int empleadoId, DateOnly fecha, TimeOnly horaEntrada, TimeOnly horaSalida)
    {
        if (empleadoId < 0)
            throw new DomainException("El identificador del empleado no puede ser negativo.");

        if (horaSalida <= horaEntrada)
            throw new DomainException("La hora de salida debe ser posterior a la hora de entrada.");

        EmpleadoId = empleadoId;
        Fecha = fecha;
        HoraEntrada = horaEntrada;
        HoraSalida = horaSalida;
    }
}
