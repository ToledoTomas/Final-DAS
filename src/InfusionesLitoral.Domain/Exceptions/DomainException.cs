namespace InfusionesLitoral.Domain.Exceptions;

/// <summary>
/// Representa una violación a una regla o invariante del dominio.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }

    public DomainException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
