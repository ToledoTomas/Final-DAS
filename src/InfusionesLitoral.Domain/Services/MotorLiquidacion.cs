using InfusionesLitoral.Domain.Common;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Domain.Services;

/// <summary>
/// Orquesta el cálculo de una liquidación mensual inmutable combinando estrategias de conceptos, demoras y horas extras.
/// </summary>
public class MotorLiquidacion
{
    private readonly CalculadoraConceptoResolver _conceptoResolver;
    private readonly ICalculadoraDemoras _calculadoraDemoras;
    private readonly ICalculadoraHorasExtras _calculadoraHorasExtras;

    public MotorLiquidacion(
        CalculadoraConceptoResolver conceptoResolver,
        ICalculadoraDemoras calculadoraDemoras,
        ICalculadoraHorasExtras calculadoraHorasExtras)
    {
        _conceptoResolver = conceptoResolver ?? throw new DomainException("El resolvedor de conceptos es obligatorio.");
        _calculadoraDemoras = calculadoraDemoras ?? throw new DomainException("La calculadora de demoras es obligatoria.");
        _calculadoraHorasExtras = calculadoraHorasExtras ?? throw new DomainException("La calculadora de horas extras es obligatoria.");
    }

    public Liquidacion Calcular(
        Empleado empleado,
        int anio,
        int mes,
        IEnumerable<ConceptoSalarial> conceptosGlobales,
        IEnumerable<Asistencia> asistenciasDelPeriodo,
        IReadOnlySet<DateOnly> feriados,
        DateTime fechaLiquidacion)
    {
        ValidarEntradas(empleado, anio, mes, conceptosGlobales, asistenciasDelPeriodo, feriados);

        decimal sueldoBase = DomainGuard.Redondear(empleado.ObtenerSueldoBase());
        var detalles = new List<LiquidacionDetalle>
        {
            new(
                descripcion: $"Sueldo base - {empleado.Rol.Nombre}",
                categoria: CategoriaDetalleLiquidacion.SueldoBase,
                cantidad: null,
                valorUnitario: null,
                importe: sueldoBase,
                conceptoSalarialId: null)
        };

        foreach (var concepto in RecopilarConceptosActivos(empleado, conceptosGlobales))
        {
            decimal importe = DomainGuard.Redondear(_conceptoResolver.Calcular(sueldoBase, concepto));
            var categoria = concepto.Tipo == TipoConcepto.Adicional
                ? CategoriaDetalleLiquidacion.Adicional
                : CategoriaDetalleLiquidacion.Deduccion;

            detalles.Add(new LiquidacionDetalle(
                descripcion: concepto.Nombre,
                categoria: categoria,
                cantidad: null,
                valorUnitario: null,
                importe: importe,
                conceptoSalarialId: concepto.Id > 0 ? concepto.Id : null));
        }

        var asistenciasFiltradas = FiltrarAsistenciasDelPeriodo(empleado, anio, mes, asistenciasDelPeriodo);

        var resultadoHoras = _calculadoraHorasExtras.Calcular(sueldoBase, asistenciasFiltradas, feriados);
        if (resultadoHoras.Horas50 > 0m || resultadoHoras.Total50 > 0m)
        {
            detalles.Add(new LiquidacionDetalle(
                descripcion: "Horas Extras 50%",
                categoria: CategoriaDetalleLiquidacion.HorasExtras50,
                cantidad: resultadoHoras.Horas50,
                valorUnitario: resultadoHoras.ValorHora50,
                importe: resultadoHoras.Total50,
                conceptoSalarialId: null));
        }

        if (resultadoHoras.Horas100 > 0m || resultadoHoras.Total100 > 0m)
        {
            detalles.Add(new LiquidacionDetalle(
                descripcion: "Horas Extras 100%",
                categoria: CategoriaDetalleLiquidacion.HorasExtras100,
                cantidad: resultadoHoras.Horas100,
                valorUnitario: resultadoHoras.ValorHora100,
                importe: resultadoHoras.Total100,
                conceptoSalarialId: null));
        }

        var resultadoDemoras = _calculadoraDemoras.Calcular(sueldoBase, asistenciasFiltradas, feriados);
        if (resultadoDemoras.DiasConDemora > 0 || resultadoDemoras.TotalDescuento > 0m)
        {
            detalles.Add(new LiquidacionDetalle(
                descripcion: "Descuento por demoras (>= 15 min)",
                categoria: CategoriaDetalleLiquidacion.DescuentoDemora,
                cantidad: resultadoDemoras.DiasConDemora,
                valorUnitario: resultadoDemoras.ValorDescuentoDiario,
                importe: resultadoDemoras.TotalDescuento,
                conceptoSalarialId: null));
        }

        return new Liquidacion(
            empleadoId: empleado.Id,
            anio: anio,
            mes: mes,
            fechaLiquidacion: fechaLiquidacion,
            areaNombre: empleado.Area.Nombre,
            rolNombre: empleado.Rol.Nombre,
            sueldoBase: sueldoBase,
            detalles: detalles);
    }

    private static void ValidarEntradas(
        Empleado empleado,
        int anio,
        int mes,
        IEnumerable<ConceptoSalarial> conceptosGlobales,
        IEnumerable<Asistencia> asistenciasDelPeriodo,
        IReadOnlySet<DateOnly> feriados)
    {
        if (empleado is null)
            throw new DomainException("El empleado es obligatorio.");

        if (!empleado.Activo)
            throw new DomainException("No se puede liquidar un empleado inactivo.");

        if (empleado.Area is null)
            throw new DomainException("El empleado debe tener un área asignada.");

        if (empleado.Rol is null)
            throw new DomainException("El empleado debe tener un rol asignado.");

        DomainGuard.RequireInRange(anio, 2000, 2100, "El año de liquidación debe estar entre 2000 y 2100.");
        DomainGuard.RequireInRange(mes, 1, 12, "El mes de liquidación debe estar entre 1 y 12.");

        if (conceptosGlobales is null)
            throw new DomainException("La colección de conceptos globales es obligatoria.");

        if (asistenciasDelPeriodo is null)
            throw new DomainException("La colección de asistencias es obligatoria.");

        if (feriados is null)
            throw new DomainException("El conjunto de feriados es obligatorio.");
    }

    private static IEnumerable<ConceptoSalarial> RecopilarConceptosActivos(
        Empleado empleado,
        IEnumerable<ConceptoSalarial> conceptosGlobales)
    {
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        var conceptos = new List<ConceptoSalarial>();

        void AgregarSiCorresponde(ConceptoSalarial concepto)
        {
            if (!concepto.Activo)
                return;

            string clave = concepto.Id > 0
                ? $"ID:{concepto.Id}"
                : $"NAME:{concepto.Nombre.Trim().ToUpperInvariant()}";

            if (vistos.Add(clave))
                conceptos.Add(concepto);
        }

        foreach (var global in conceptosGlobales)
        {
            if (global is null)
                throw new DomainException("La colección de conceptos globales no puede contener elementos nulos.");

            AgregarSiCorresponde(global);
        }

        foreach (var asignado in empleado.ConceptosAsignados)
        {
            if (asignado.ConceptoSalarial is null)
                throw new DomainException("Los conceptos asignados al empleado deben estar cargados para calcular la liquidación.");

            AgregarSiCorresponde(asignado.ConceptoSalarial);
        }

        return conceptos;
    }

    private static List<Asistencia> FiltrarAsistenciasDelPeriodo(
        Empleado empleado,
        int anio,
        int mes,
        IEnumerable<Asistencia> asistenciasDelPeriodo)
    {
        var resultado = new List<Asistencia>();

        foreach (var asistencia in asistenciasDelPeriodo)
        {
            if (asistencia is null)
                throw new DomainException("La colección de asistencias no puede contener elementos nulos.");

            if (asistencia.Fecha.Year != anio || asistencia.Fecha.Month != mes)
                continue;

            if (empleado.Id > 0 && asistencia.EmpleadoId > 0 && asistencia.EmpleadoId != empleado.Id)
                continue;

            resultado.Add(asistencia);
        }

        return resultado;
    }
}
