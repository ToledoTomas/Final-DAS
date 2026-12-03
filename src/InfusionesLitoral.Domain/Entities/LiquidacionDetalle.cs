using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Línea inmutable dentro del detalle de una liquidación mensual.
/// </summary>
public class LiquidacionDetalle
{
    public int Id { get; private set; }
    public int LiquidacionId { get; private set; }
    public string Descripcion { get; private set; } = string.Empty;
    public CategoriaDetalleLiquidacion Categoria { get; private set; }
    public decimal? Cantidad { get; private set; }
    public decimal? ValorUnitario { get; private set; }
    public decimal Importe { get; private set; }
    public int? ConceptoSalarialId { get; private set; }

    protected LiquidacionDetalle()
    {
    }

    public LiquidacionDetalle(
        string descripcion,
        CategoriaDetalleLiquidacion categoria,
        decimal? cantidad,
        decimal? valorUnitario,
        decimal importe,
        int? conceptoSalarialId = null)
    {
        Descripcion = DomainGuard.RequireNotBlank(
            descripcion,
            "La descripción del detalle de liquidación es obligatoria.",
            200,
            "La descripción del detalle de liquidación no puede superar los 200 caracteres.");

        if (!Enum.IsDefined(categoria))
            throw new DomainException("La categoría del detalle de liquidación no es válida.");

        if (cantidad.HasValue)
            DomainGuard.RequireNonNegative(cantidad.Value, "La cantidad del detalle de liquidación no puede ser negativa.");

        if (valorUnitario.HasValue)
            DomainGuard.RequireNonNegative(valorUnitario.Value, "El valor unitario del detalle de liquidación no puede ser negativo.");

        DomainGuard.RequireNonNegative(importe, "El importe del detalle de liquidación no puede ser negativo.");

        if (conceptoSalarialId.HasValue)
            DomainGuard.RequirePositive(conceptoSalarialId.Value, "El identificador del concepto salarial debe ser positivo.");

        Categoria = categoria;
        Cantidad = cantidad.HasValue ? DomainGuard.Redondear(cantidad.Value) : null;
        ValorUnitario = valorUnitario.HasValue ? DomainGuard.Redondear(valorUnitario.Value) : null;
        Importe = DomainGuard.Redondear(importe);
        ConceptoSalarialId = conceptoSalarialId;
    }
}
