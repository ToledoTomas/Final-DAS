using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Common;

internal static class DomainGuard
{
    public static string RequireNotBlank(string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException(message);

        return value.Trim();
    }

    public static int RequirePositive(int value, string message)
    {
        if (value <= 0)
            throw new DomainException(message);

        return value;
    }

    public static decimal RequirePositive(decimal value, string message)
    {
        if (value <= 0)
            throw new DomainException(message);

        return value;
    }
}
