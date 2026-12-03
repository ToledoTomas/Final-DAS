using System.Reflection;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;
using InfusionesLitoral.Domain.Services;

namespace InfusionesLitoral.Tests.Domain;

public class MotorLiquidacionTests
{
    private static readonly DateTime FechaLiquidacionEjemplo = new(2026, 11, 30, 18, 0, 0);

    private static void SetId<T>(T entity, int id) where T : class
    {
        var prop = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prop!.SetValue(entity, id);
    }

    private static MotorLiquidacion CrearMotor()
    {
        var resolver = new CalculadoraConceptoResolver(
        [
            new CalculadoraMontoFijoStrategy(),
            new CalculadoraPorcentajeStrategy()
        ]);

        return new MotorLiquidacion(
            resolver,
            new CalculadoraDemorasEstandar(),
            new CalculadoraHorasExtrasEstandar());
    }

    private static (Area Area, Rol Rol, Empleado Empleado) CrearEmpleado(
        decimal sueldoBase = 900_000m,
        int legajo = 1001,
        string rolNombre = "Operario")
    {
        var area = new Area("Producción");
        var rol = new Rol(rolNombre, area, sueldoBase);
        var empleado = new Empleado(
            legajo: legajo,
            dni: "30123456",
            nombre: "Juan",
            apellido: "Pérez",
            fechaIngreso: new DateOnly(2022, 1, 10),
            area: area,
            rol: rol);

        return (area, rol, empleado);
    }

    [Fact]
    public void EjemploPdf_Demoras_SueldoBase900000_DosDiasConDemora_Descuenta6000()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);
        var motor = CrearMotor();
        var asistencias = new[]
        {
            new Asistencia(0, new DateOnly(2026, 11, 3), new TimeOnly(8, 20), new TimeOnly(17, 0)),
            new Asistencia(0, new DateOnly(2026, 11, 4), new TimeOnly(8, 20), new TimeOnly(17, 0))
        };

        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: Array.Empty<ConceptoSalarial>(),
            asistenciasDelPeriodo: asistencias,
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(900_000m, liquidacion.SueldoBase);
        Assert.Equal(6_000m, liquidacion.TotalDescuentosDemoras);
        Assert.Equal(894_000m, liquidacion.SueldoNeto);

        var detalleDemora = Assert.Single(
            liquidacion.Detalles,
            d => d.Categoria == CategoriaDetalleLiquidacion.DescuentoDemora);
        Assert.Equal(2m, detalleDemora.Cantidad);
        Assert.Equal(3_000m, detalleDemora.ValorUnitario);
        Assert.Equal(6_000m, detalleDemora.Importe);
        Assert.Null(detalleDemora.ConceptoSalarialId);
    }

    [Fact]
    public void Demoras_LimiteExacto_0810NoDescuenta_0815SiDescuenta()
    {
        var calcDemoras = new CalculadoraDemorasEstandar();
        var asistencias = new[]
        {
            new Asistencia(0, new DateOnly(2026, 11, 2), new TimeOnly(7, 55), new TimeOnly(17, 0)),
            new Asistencia(0, new DateOnly(2026, 11, 3), new TimeOnly(8, 5), new TimeOnly(17, 0)),
            new Asistencia(0, new DateOnly(2026, 11, 4), new TimeOnly(8, 10), new TimeOnly(17, 0)),
            new Asistencia(0, new DateOnly(2026, 11, 5), new TimeOnly(8, 15), new TimeOnly(17, 0)),
            new Asistencia(0, new DateOnly(2026, 11, 6), new TimeOnly(8, 18), new TimeOnly(17, 0)),
            new Asistencia(0, new DateOnly(2026, 11, 9), new TimeOnly(8, 25), new TimeOnly(17, 0))
        };

        var resultado = calcDemoras.Calcular(900_000m, asistencias, new HashSet<DateOnly>());

        Assert.Equal(3, resultado.DiasConDemora);
        Assert.Equal(3_000m, resultado.ValorDescuentoDiario);
        Assert.Equal(9_000m, resultado.TotalDescuento);
    }

    [Fact]
    public void EjemploPdf_HorasExtrasDiaHabil_SueldoBase900000_2Horas_Suma13500()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);
        var motor = CrearMotor();
        var asistencias = new[]
        {
            new Asistencia(0, new DateOnly(2026, 11, 3), new TimeOnly(8, 0), new TimeOnly(19, 0))
        };

        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: Array.Empty<ConceptoSalarial>(),
            asistenciasDelPeriodo: asistencias,
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(13_500m, liquidacion.TotalHorasExtras);
        Assert.Equal(913_500m, liquidacion.SueldoNeto);

        var detalleExtra = Assert.Single(
            liquidacion.Detalles,
            d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50);
        Assert.Equal(2m, detalleExtra.Cantidad);
        Assert.Equal(6_750m, detalleExtra.ValorUnitario);
        Assert.Equal(13_500m, detalleExtra.Importe);
    }

    [Fact]
    public void HorasExtras_FraccionMediaHora_1730Y1830_CalculaProporcionalExacto()
    {
        var calcExtras = new CalculadoraHorasExtrasEstandar();
        var asistencias = new[]
        {
            new Asistencia(0, new DateOnly(2026, 11, 3), new TimeOnly(8, 0), new TimeOnly(17, 30)),
            new Asistencia(0, new DateOnly(2026, 11, 4), new TimeOnly(8, 0), new TimeOnly(18, 30))
        };

        var resultado = calcExtras.Calcular(900_000m, asistencias, new HashSet<DateOnly>());

        Assert.Equal(2m, resultado.Horas50);
        Assert.Equal(6_750m, resultado.ValorHora50);
        Assert.Equal(13_500m, resultado.Total50);
        Assert.Equal(0m, resultado.Horas100);
        Assert.Equal(0m, resultado.Total100);
    }

    [Fact]
    public void HorasExtras_SabadoYDomingo_TodasLasHorasTrabajadasAl100()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);
        var motor = CrearMotor();
        var asistencias = new[]
        {
            // Sábado 2026-11-07: 5 horas al 100%
            new Asistencia(0, new DateOnly(2026, 11, 7), new TimeOnly(8, 0), new TimeOnly(13, 0)),
            // Domingo 2026-11-08: 2 horas al 100%
            new Asistencia(0, new DateOnly(2026, 11, 8), new TimeOnly(9, 0), new TimeOnly(11, 0))
        };

        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: Array.Empty<ConceptoSalarial>(),
            asistenciasDelPeriodo: asistencias,
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(0m, liquidacion.TotalDescuentosDemoras);
        Assert.Equal(63_000m, liquidacion.TotalHorasExtras);

        var detalle100 = Assert.Single(
            liquidacion.Detalles,
            d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras100);
        Assert.Equal(7m, detalle100.Cantidad);
        Assert.Equal(9_000m, detalle100.ValorUnitario);
        Assert.Equal(63_000m, detalle100.Importe);
    }

    [Fact]
    public void ReviewFocus_FeriadoEnDiaHabilConEntradaTardia_NoDescuentaDemoraYTodasLasHorasAl100()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);
        var motor = CrearMotor();
        var feriadoViernes = new DateOnly(2026, 11, 20);
        var feriados = new HashSet<DateOnly> { feriadoViernes };
        var asistencias = new[]
        {
            new Asistencia(0, feriadoViernes, new TimeOnly(8, 30), new TimeOnly(13, 0))
        };

        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: Array.Empty<ConceptoSalarial>(),
            asistenciasDelPeriodo: asistencias,
            feriados: feriados,
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(0m, liquidacion.TotalDescuentosDemoras);
        Assert.DoesNotContain(liquidacion.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.DescuentoDemora);
        Assert.DoesNotContain(liquidacion.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50);
        Assert.Equal(40_500m, liquidacion.TotalHorasExtras);

        var detalle100 = Assert.Single(
            liquidacion.Detalles,
            d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras100);
        Assert.Equal(4.5m, detalle100.Cantidad);
        Assert.Equal(9_000m, detalle100.ValorUnitario);
        Assert.Equal(40_500m, detalle100.Importe);
    }

    [Fact]
    public void ReviewFocus_DiaHabilEntradaPosteriorA1700_SoloCuentaHorasTrabajadas()
    {
        var calcDemoras = new CalculadoraDemorasEstandar();
        var calcExtras = new CalculadoraHorasExtrasEstandar();
        var asistencias = new[]
        {
            new Asistencia(0, new DateOnly(2026, 11, 4), new TimeOnly(18, 0), new TimeOnly(20, 0))
        };
        var feriados = new HashSet<DateOnly>();

        var resultadoExtras = calcExtras.Calcular(900_000m, asistencias, feriados);
        var resultadoDemoras = calcDemoras.Calcular(900_000m, asistencias, feriados);

        Assert.Equal(2m, resultadoExtras.Horas50);
        Assert.Equal(13_500m, resultadoExtras.Total50);
        Assert.Equal(1, resultadoDemoras.DiasConDemora);
        Assert.Equal(3_000m, resultadoDemoras.TotalDescuento);
    }

    [Fact]
    public void MismoDiaHabil_DemoraYHoraExtraSimultanea_Legajo1011()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m, legajo: 1011);
        var motor = CrearMotor();
        var asistencias = new[]
        {
            new Asistencia(0, new DateOnly(2026, 11, 3), new TimeOnly(8, 25), new TimeOnly(17, 30))
        };

        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: Array.Empty<ConceptoSalarial>(),
            asistenciasDelPeriodo: asistencias,
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(3_000m, liquidacion.TotalDescuentosDemoras);
        Assert.Equal(3_375m, liquidacion.TotalHorasExtras);
        Assert.Equal(900_375m, liquidacion.SueldoNeto);

        var detalle50 = Assert.Single(liquidacion.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50);
        Assert.Equal(0.5m, detalle50.Cantidad);
        Assert.Equal(3_375m, detalle50.Importe);
    }

    [Fact]
    public void ReviewFocus_ConceptoAsignadoQueTambienEsGlobal_NoSeDuplica_YConceptoInactivoSeIgnora()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);
        SetId(empleado, 10);

        var presentismoGlobal = new ConceptoSalarial(
            "Presentismo",
            TipoConcepto.Adicional,
            TipoCalculoConcepto.Porcentaje,
            8.33m,
            esGlobal: true);
        SetId(presentismoGlobal, 1);

        var inactivoGlobal = new ConceptoSalarial(
            "Bono Obsoleto",
            TipoConcepto.Adicional,
            TipoCalculoConcepto.MontoFijo,
            25_000m,
            esGlobal: true);
        SetId(inactivoGlobal, 2);
        inactivoGlobal.Desactivar();

        var viaticosAsignado = new ConceptoSalarial(
            "Viáticos",
            TipoConcepto.Adicional,
            TipoCalculoConcepto.MontoFijo,
            50_000m,
            esGlobal: false);
        SetId(viaticosAsignado, 3);

        var inactivoAsignado = new ConceptoSalarial(
            "Seguro Inactivo",
            TipoConcepto.Deduccion,
            TipoCalculoConcepto.MontoFijo,
            10_000m,
            esGlobal: false);
        SetId(inactivoAsignado, 4);
        inactivoAsignado.Desactivar();

        // Presentismo aparece tanto en conceptosGlobales como en empleado.ConceptosAsignados
        empleado.AgregarConcepto(presentismoGlobal);
        empleado.AgregarConcepto(viaticosAsignado);
        empleado.AgregarConcepto(inactivoAsignado);

        var motor = CrearMotor();
        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: [presentismoGlobal, inactivoGlobal],
            asistenciasDelPeriodo: Array.Empty<Asistencia>(),
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        var detallesPresentismo = liquidacion.Detalles
            .Where(d => d.ConceptoSalarialId == 1)
            .ToList();
        Assert.Single(detallesPresentismo);

        Assert.DoesNotContain(liquidacion.Detalles, d => d.ConceptoSalarialId == 2);
        Assert.DoesNotContain(liquidacion.Detalles, d => d.ConceptoSalarialId == 4);
        Assert.Single(liquidacion.Detalles, d => d.ConceptoSalarialId == 3);
        Assert.Equal(74_970m + 50_000m, liquidacion.TotalAdicionales);
        Assert.Equal(0m, liquidacion.TotalDeducciones);
    }

    [Fact]
    public void Conceptos_FijosYPorcentuales_AdicionalesYDeducciones_CalculaSueldoNetoExacto()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);

        var jubilacion = new ConceptoSalarial("Jubilación", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 11m, esGlobal: true);
        var obraSocial = new ConceptoSalarial("Obra Social", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 3m, esGlobal: true);
        var presentismo = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 8.33m, esGlobal: true);
        var viaticos = new ConceptoSalarial("Viáticos", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 50_000m, esGlobal: false);
        SetId(jubilacion, 1);
        SetId(obraSocial, 2);
        SetId(presentismo, 3);
        SetId(viaticos, 4);

        empleado.AgregarConcepto(viaticos);

        var motor = CrearMotor();
        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: [jubilacion, obraSocial, presentismo],
            asistenciasDelPeriodo: Array.Empty<Asistencia>(),
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(900_000m, liquidacion.SueldoBase);
        Assert.Equal(124_970m, liquidacion.TotalAdicionales);
        Assert.Equal(126_000m, liquidacion.TotalDeducciones);
        Assert.Equal(0m, liquidacion.TotalHorasExtras);
        Assert.Equal(0m, liquidacion.TotalDescuentosDemoras);
        Assert.Equal(898_970m, liquidacion.SueldoNeto);
    }

    [Fact]
    public void SinAsistenciasEnPeriodo_CobraSueldoBaseYConceptos_ExtrasYDemorasCero()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 900_000m);
        var presentismo = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 10m, esGlobal: true);

        var motor = CrearMotor();
        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: [presentismo],
            asistenciasDelPeriodo: Array.Empty<Asistencia>(),
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(900_000m, liquidacion.SueldoBase);
        Assert.Equal(90_000m, liquidacion.TotalAdicionales);
        Assert.Equal(0m, liquidacion.TotalHorasExtras);
        Assert.Equal(0m, liquidacion.TotalDescuentosDemoras);
        Assert.Equal(990_000m, liquidacion.SueldoNeto);
        Assert.Equal(2, liquidacion.Detalles.Count);
    }

    [Fact]
    public void ReviewFocus_DeduccionesMayoresAlBruto_ConservaSueldoNetoNegativoExacto()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 100_000m);
        var embargo = new ConceptoSalarial("Embargo Judicial", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 90m, esGlobal: false);
        var multa = new ConceptoSalarial("Descuento Especial", TipoConcepto.Deduccion, TipoCalculoConcepto.MontoFijo, 35_000m, esGlobal: false);
        SetId(embargo, 10);
        SetId(multa, 11);

        empleado.AgregarConcepto(embargo);
        empleado.AgregarConcepto(multa);

        var motor = CrearMotor();
        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: Array.Empty<ConceptoSalarial>(),
            asistenciasDelPeriodo: Array.Empty<Asistencia>(),
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(100_000m, liquidacion.SueldoBase);
        Assert.Equal(125_000m, liquidacion.TotalDeducciones);
        Assert.Equal(-25_000m, liquidacion.SueldoNeto);
    }

    [Fact]
    public void SnapshotInmutable_ModificarRolSueldoBaseDespues_NoAlteraLiquidacionGenerada()
    {
        var (area, rol, empleado) = CrearEmpleado(sueldoBase: 900_000m, rolNombre: "Operario");
        var presentismo = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 10m, esGlobal: true);
        SetId(presentismo, 1);

        var motor = CrearMotor();
        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: [presentismo],
            asistenciasDelPeriodo: Array.Empty<Asistencia>(),
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        // Mutaciones posteriores en entidades maestras
        area.ActualizarNombre("Planta Industrial");
        rol.Actualizar("Operario Senior", 1_500_000m);
        presentismo.Actualizar("Presentismo Nuevo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 20m, true);

        Assert.Equal("Producción", liquidacion.AreaNombre);
        Assert.Equal("Operario", liquidacion.RolNombre);
        Assert.Equal(900_000m, liquidacion.SueldoBase);
        Assert.Equal(90_000m, liquidacion.TotalAdicionales);
        Assert.Equal(990_000m, liquidacion.SueldoNeto);
    }

    [Fact]
    public void Validaciones_EmpleadoInactivoOPeriodoInvalido_LanzaDomainException()
    {
        var (_, _, empleado) = CrearEmpleado();
        var motor = CrearMotor();

        Assert.Throws<DomainException>(() => motor.Calcular(
            empleado, 1999, 11, Array.Empty<ConceptoSalarial>(), Array.Empty<Asistencia>(), new HashSet<DateOnly>(), FechaLiquidacionEjemplo));
        Assert.Throws<DomainException>(() => motor.Calcular(
            empleado, 2026, 13, Array.Empty<ConceptoSalarial>(), Array.Empty<Asistencia>(), new HashSet<DateOnly>(), FechaLiquidacionEjemplo));

        empleado.Desactivar();
        Assert.Throws<DomainException>(() => motor.Calcular(
            empleado, 2026, 11, Array.Empty<ConceptoSalarial>(), Array.Empty<Asistencia>(), new HashSet<DateOnly>(), FechaLiquidacionEjemplo));
    }

    [Fact]
    public void RedondeoAwayFromZeroYAsistenciasFueraDePeriodoOEmpleado_SeManejanCorrectamente()
    {
        var (_, _, empleado) = CrearEmpleado(sueldoBase: 331m);
        SetId(empleado, 1);

        // 331 * 1.5 / 100 = 4.965 -> AwayFromZero = 4.97 (ToEven sería 4.96)
        var concepto = new ConceptoSalarial("Prueba Redondeo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 1.5m, esGlobal: true);
        var asistencias = new[]
        {
            // Fuera de mes (octubre) -> debe ignorarse
            new Asistencia(1, new DateOnly(2026, 10, 31), new TimeOnly(8, 30), new TimeOnly(19, 0)),
            // Otro empleado -> debe ignorarse
            new Asistencia(2, new DateOnly(2026, 11, 3), new TimeOnly(8, 30), new TimeOnly(19, 0))
        };

        var motor = CrearMotor();
        var liquidacion = motor.Calcular(
            empleado,
            anio: 2026,
            mes: 11,
            conceptosGlobales: [concepto],
            asistenciasDelPeriodo: asistencias,
            feriados: new HashSet<DateOnly>(),
            fechaLiquidacion: FechaLiquidacionEjemplo);

        Assert.Equal(4.97m, liquidacion.TotalAdicionales);
        Assert.Equal(0m, liquidacion.TotalHorasExtras);
        Assert.Equal(0m, liquidacion.TotalDescuentosDemoras);
        Assert.Equal(335.97m, liquidacion.SueldoNeto);
    }
}
