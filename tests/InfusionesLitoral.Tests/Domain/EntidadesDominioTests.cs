using System.Reflection;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Tests.Domain;

public class EntidadesDominioTests
{
    private static void SetId<T>(T entity, int id) where T : class
    {
        var prop = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prop!.SetValue(entity, id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Area_NombreVacio_LanzaDomainException(string nombre)
    {
        Assert.Throws<DomainException>(() => new Area(nombre));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-150000)]
    public void Rol_SueldoBaseCeroONegativo_LanzaDomainException(decimal sueldoBase)
    {
        var area = new Area("Producción");
        Assert.Throws<DomainException>(() => new Rol("Operario", area, sueldoBase));
        Assert.Throws<DomainException>(() => new Rol("Operario", 1, sueldoBase));
    }

    [Fact]
    public void Empleado_RolDeOtraArea_LanzaDomainException()
    {
        var areaProduccion = new Area("Producción");
        SetId(areaProduccion, 1);
        var rolLogistica = new Rol("Chofer", areaId: 2, sueldoBase: 500_000m);

        Assert.Throws<DomainException>(() => new Empleado(
            legajo: 1001,
            dni: "30123456",
            nombre: "Juan",
            apellido: "Pérez",
            fechaIngreso: new DateOnly(2024, 3, 1),
            area: areaProduccion,
            rol: rolLogistica));

        var areaSinPersistir1 = new Area("Producción");
        var areaSinPersistir2 = new Area("Logística");
        var rolSinPersistir = new Rol("Chofer", areaSinPersistir2, 500_000m);

        Assert.Throws<DomainException>(() => new Empleado(
            legajo: 1002,
            dni: "30123457",
            nombre: "Ana",
            apellido: "Gómez",
            fechaIngreso: new DateOnly(2024, 3, 1),
            area: areaSinPersistir1,
            rol: rolSinPersistir));
    }

    [Theory]
    [InlineData(0, "30123456")]
    [InlineData(-5, "30123456")]
    [InlineData(100, "123456")]
    [InlineData(100, "1234567890")]
    [InlineData(100, "30A23456")]
    [InlineData(100, "")]
    public void Empleado_DniInvalidoOLegajoNoPositivo_LanzaDomainException(int legajo, string dni)
    {
        var area = new Area("Producción");
        var rol = new Rol("Operario", area, 450_000m);

        Assert.Throws<DomainException>(() => new Empleado(
            legajo: legajo,
            dni: dni,
            nombre: "Carlos",
            apellido: "López",
            fechaIngreso: new DateOnly(2023, 5, 10),
            area: area,
            rol: rol));
    }

    [Fact]
    public void Empleado_FechaIngresoFutura_LanzaDomainException()
    {
        var area = new Area("Administración");
        var rol = new Rol("Analista", area, 600_000m);
        var fechaFutura = DateOnly.FromDateTime(DateTime.Today).AddDays(1);

        Assert.Throws<DomainException>(() => new Empleado(
            legajo: 2001,
            dni: "32111222",
            nombre: "Lucía",
            apellido: "Martínez",
            fechaIngreso: fechaFutura,
            area: area,
            rol: rol));
    }

    [Fact]
    public void Empleado_ObtenerSueldoBase_DevuelveSueldoDelRolAsignado()
    {
        var area = new Area("Producción");
        var rol = new Rol("Supervisor", area, 850_000m);
        var empleado = new Empleado(
            legajo: 1010,
            dni: "28999888",
            nombre: "Marcos",
            apellido: "Sosa",
            fechaIngreso: new DateOnly(2022, 1, 15),
            area: area,
            rol: rol);

        Assert.Equal(850_000m, empleado.ObtenerSueldoBase());
        Assert.Same(area, rol.Area);
        Assert.Equal("Marcos Sosa", empleado.NombreCompleto);
    }

    [Fact]
    public void Empleado_ObtenerSueldoBase_SinRolCargado_LanzaDomainException()
    {
        var empleadoSinRol = (Empleado)Activator.CreateInstance(typeof(Empleado), nonPublic: true)!;

        var ex = Assert.Throws<DomainException>(() => empleadoSinRol.ObtenerSueldoBase());
        Assert.Contains("rol cargado", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100.01)]
    public void ConceptoSalarial_PorcentajeMayorA100ONoPositivo_LanzaDomainException(decimal valor)
    {
        Assert.Throws<DomainException>(() => new ConceptoSalarial(
            nombre: "Presentismo",
            tipo: TipoConcepto.Adicional,
            tipoCalculo: TipoCalculoConcepto.Porcentaje,
            valor: valor,
            esGlobal: true));
    }

    [Fact]
    public void ConceptoSalarial_MontoFijoValidoYPorcentajeValido_CreaCorrectamente()
    {
        var montoFijo = new ConceptoSalarial(
            nombre: "  Bono Refrigerio  ",
            tipo: TipoConcepto.Adicional,
            tipoCalculo: TipoCalculoConcepto.MontoFijo,
            valor: 45_000m,
            esGlobal: false);

        var porcentaje = new ConceptoSalarial(
            nombre: "Jubilación",
            tipo: TipoConcepto.Deduccion,
            tipoCalculo: TipoCalculoConcepto.Porcentaje,
            valor: 11m,
            esGlobal: true);

        Assert.Equal("Bono Refrigerio", montoFijo.Nombre);
        Assert.Equal(TipoConcepto.Adicional, montoFijo.Tipo);
        Assert.Equal(TipoCalculoConcepto.MontoFijo, montoFijo.TipoCalculo);
        Assert.Equal(45_000m, montoFijo.Valor);
        Assert.False(montoFijo.EsGlobal);
        Assert.True(montoFijo.Activo);

        Assert.Equal("Jubilación", porcentaje.Nombre);
        Assert.Equal(TipoConcepto.Deduccion, porcentaje.Tipo);
        Assert.Equal(TipoCalculoConcepto.Porcentaje, porcentaje.TipoCalculo);
        Assert.Equal(11m, porcentaje.Valor);
        Assert.True(porcentaje.EsGlobal);
        Assert.True(porcentaje.Activo);
    }

    [Theory]
    [InlineData(8, 0, 8, 0)]
    [InlineData(17, 0, 16, 30)]
    public void Asistencia_HoraSalidaMenorOIgualAEntrada_LanzaDomainException(
        int horaEntrada, int minEntrada, int horaSalida, int minSalida)
    {
        var fecha = new DateOnly(2026, 3, 10);
        var entrada = new TimeOnly(horaEntrada, minEntrada);
        var salida = new TimeOnly(horaSalida, minSalida);

        Assert.Throws<DomainException>(() => new Asistencia(1, fecha, entrada, salida));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Feriado_DescripcionVacia_LanzaDomainException(string descripcion)
    {
        Assert.Throws<DomainException>(() => new Feriado(new DateOnly(2026, 5, 25), descripcion));
    }

    [Fact]
    public void Empleado_AgregarYReemplazarConceptos_GestionaColeccionSinDuplicados()
    {
        var area = new Area("Producción");
        var rol = new Rol("Operario", area, 500_000m);
        var empleado = new Empleado(1005, "33444555", "Laura", "Díaz", new DateOnly(2023, 8, 1), area, rol);
        SetId(empleado, 10);

        var c1 = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 10m, false);
        SetId(c1, 1);

        empleado.AgregarConcepto(c1);
        empleado.AgregarConcepto(c1);

        Assert.Single(empleado.ConceptosAsignados);
        Assert.Equal(1, empleado.ConceptosAsignados.First().ConceptoSalarialId);

        empleado.ReemplazarConceptos(new[] { 2, 3, 2 });

        Assert.Equal(2, empleado.ConceptosAsignados.Count);
        Assert.Contains(empleado.ConceptosAsignados, x => x.ConceptoSalarialId == 2);
        Assert.Contains(empleado.ConceptosAsignados, x => x.ConceptoSalarialId == 3);
    }

    [Fact]
    public void Entidades_LongitudesEnLimite_AceptaDespuesDeTrim()
    {
        var area = new Area($"  {new string('A', 100)}  ");
        var rol = new Rol($"  {new string('R', 100)}  ", area, 500_000m);
        var empleado = new Empleado(
            1020,
            "30123456",
            $"  {new string('N', 100)}  ",
            $"  {new string('P', 100)}  ",
            new DateOnly(2024, 1, 10),
            area,
            rol);
        var concepto = new ConceptoSalarial(
            $"  {new string('C', 120)}  ",
            TipoConcepto.Adicional,
            TipoCalculoConcepto.MontoFijo,
            10_000m,
            false);
        var feriado = new Feriado(new DateOnly(2026, 7, 9), $"  {new string('F', 150)}  ");

        Assert.Equal(100, area.Nombre.Length);
        Assert.Equal(100, rol.Nombre.Length);
        Assert.Equal(100, empleado.Nombre.Length);
        Assert.Equal(100, empleado.Apellido.Length);
        Assert.Equal(120, concepto.Nombre.Length);
        Assert.Equal(150, feriado.Descripcion.Length);
    }

    [Fact]
    public void Entidades_LongitudesExcedidas_LanzaDomainException()
    {
        var areaValida = new Area("Producción");
        var rolValido = new Rol("Operario", areaValida, 500_000m);

        Assert.Throws<DomainException>(() => new Area(new string('A', 101)));
        Assert.Throws<DomainException>(() => areaValida.ActualizarNombre(new string('A', 101)));

        Assert.Throws<DomainException>(() => new Rol(new string('R', 101), areaValida, 500_000m));
        Assert.Throws<DomainException>(() => rolValido.Actualizar(new string('R', 101), 500_000m));

        Assert.Throws<DomainException>(() => new Empleado(
            1021, "30123456", new string('N', 101), "Pérez", new DateOnly(2024, 1, 10), areaValida, rolValido));
        Assert.Throws<DomainException>(() => new Empleado(
            1022, "30123456", "Juan", new string('P', 101), new DateOnly(2024, 1, 10), areaValida, rolValido));

        Assert.Throws<DomainException>(() => new ConceptoSalarial(
            new string('C', 121), TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 10_000m, false));

        Assert.Throws<DomainException>(() => new Feriado(new DateOnly(2026, 7, 9), new string('F', 151)));
    }
}
