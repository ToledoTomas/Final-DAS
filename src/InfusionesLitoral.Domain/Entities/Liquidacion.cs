using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Entities;

/// <summary>
/// Recibo histórico e inmutable de la liquidación mensual de sueldo de un empleado.
/// </summary>
public class Liquidacion
{
    private readonly List<LiquidacionDetalle> _detalles = new();

    public int Id { get; private set; }
    public int EmpleadoId { get; private set; }
    public Empleado? Empleado { get; private set; }
    public int Anio { get; private set; }
    public int Mes { get; private set; }
    public DateTime FechaLiquidacion { get; private set; }
    public string AreaNombre { get; private set; } = string.Empty;
    public string RolNombre { get; private set; } = string.Empty;
    public decimal SueldoBase { get; private set; }
    public decimal TotalAdicionales { get; private set; }
    public decimal TotalHorasExtras { get; private set; }
    public decimal TotalDeducciones { get; private set; }
    public decimal TotalDescuentosDemoras { get; private set; }
    public decimal SueldoNeto { get; private set; }
    public IReadOnlyCollection<LiquidacionDetalle> Detalles => _detalles.AsReadOnly();

    protected Liquidacion()
    {
    }

    public Liquidacion(
        int empleadoId,
        int anio,
        int mes,
        DateTime fechaLiquidacion,
        string areaNombre,
        string rolNombre,
        decimal sueldoBase,
        IEnumerable<LiquidacionDetalle> detalles)
    {
        if (empleadoId < 0)
            throw new DomainException("El identificador del empleado no puede ser negativo.");

        Anio = DomainGuard.RequireInRange(anio, 2000, 2100, "El año de liquidación debe estar entre 2000 y 2100.");
        Mes = DomainGuard.RequireInRange(mes, 1, 12, "El mes de liquidación debe estar entre 1 y 12.");
        AreaNombre = DomainGuard.RequireNotBlank(
            areaNombre,
            "El nombre del área es obligatorio.",
            100,
            "El nombre del área no puede superar los 100 caracteres.");
        RolNombre = DomainGuard.RequireNotBlank(
            rolNombre,
            "El nombre del rol es obligatorio.",
            100,
            "El nombre del rol no puede superar los 100 caracteres.");
        SueldoBase = DomainGuard.Redondear(
            DomainGuard.RequirePositive(sueldoBase, "El sueldo base debe ser mayor a cero."));

        if (detalles is null)
            throw new DomainException("La colección de detalles de liquidación es obligatoria.");

        foreach (var detalle in detalles)
        {
            if (detalle is null)
                throw new DomainException("El detalle de liquidación no puede contener elementos nulos.");

            _detalles.Add(detalle);
        }

        EmpleadoId = empleadoId;
        FechaLiquidacion = fechaLiquidacion;

        TotalAdicionales = SumarPorCategoria(CategoriaDetalleLiquidacion.Adicional);
        TotalHorasExtras = SumarPorCategoria(
            CategoriaDetalleLiquidacion.HorasExtras50,
            CategoriaDetalleLiquidacion.HorasExtras100);
        TotalDeducciones = SumarPorCategoria(CategoriaDetalleLiquidacion.Deduccion);
        TotalDescuentosDemoras = SumarPorCategoria(CategoriaDetalleLiquidacion.DescuentoDemora);
        SueldoNeto = SueldoBase + TotalAdicionales + TotalHorasExtras - TotalDeducciones - TotalDescuentosDemoras;
    }

    private decimal SumarPorCategoria(params CategoriaDetalleLiquidacion[] categorias)
        => _detalles
            .Where(d => categorias.Contains(d.Categoria))
            .Sum(d => d.Importe);
}
