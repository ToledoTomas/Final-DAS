using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Common;

internal static class DomainGuard
{
    public static string RequireNotBlank(
        string? value,
        string emptyMessage,
        int? maxLength = null,
        string? maxLengthMessage = null)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException(emptyMessage);

        var trimmed = value.Trim();
        if (maxLength.HasValue && trimmed.Length > maxLength.Value)
            throw new DomainException(maxLengthMessage ?? $"La longitud máxima permitida es de {maxLength.Value} caracteres.");

        return trimmed;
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
