using ClosedXML.Excel;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Services;
using InfusionesLitoral.Infrastructure;
using InfusionesLitoral.Infrastructure.Excel;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.Tests.Infrastructure;

public class ExcelRegistrosIntegrationTests
{
    private static string RegistrosXlsxPath
        => Path.Combine(AppContext.BaseDirectory, "Registros.xlsx");

    private static async Task<SqliteTestDb> CreateSeededSqliteDbAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        await using (var pragmaCmd = connection.CreateCommand())
        {
            pragmaCmd.CommandText = "PRAGMA foreign_keys = ON;";
            await pragmaCmd.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();
        await DataSeeder.SeedAsync(context);

        return new SqliteTestDb(connection, options, context);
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

    [Fact]
    public async Task ImportarRegistrosXlsxReal_Importa12EmpleadosY28AsistenciasSinErrores()
    {
        Assert.True(File.Exists(RegistrosXlsxPath), $"No se encontró el archivo {RegistrosXlsxPath}");

        await using var testDb = await CreateSeededSqliteDbAsync();
        await using var uow = new UnitOfWork(testDb.Context);
        var reader = new ClosedXmlExcelImportReader();
        var importService = new ImportacionExcelService(uow, reader);

        var resultado = await importService.ImportarAsync(
            RegistrosXlsxPath,
            importarEmpleados: true,
            importarAsistencias: true);

        Assert.True(resultado.IsSuccess, resultado.Error);
        Assert.NotNull(resultado.Value);
        Assert.Equal(12, resultado.Value!.EmpleadosImportados);
        Assert.Equal(0, resultado.Value.EmpleadosOmitidos);
        Assert.Equal(28, resultado.Value.AsistenciasImportadas);
        Assert.Equal(0, resultado.Value.AsistenciasOmitidas);
        Assert.Empty(resultado.Value.Errores);
        Assert.Empty(resultado.Value.Advertencias);

        await using var freshDb = testDb.CreateFreshContext();
        Assert.Equal(12, await freshDb.Empleados.CountAsync());
        Assert.Equal(28, await freshDb.Asistencias.CountAsync());

        var emp1001 = await freshDb.Empleados
            .Include(e => e.Area)
            .Include(e => e.Rol)
            .SingleAsync(e => e.Legajo == 1001);
        Assert.Equal("28456789", emp1001.Dni);
        Assert.Equal("Juan", emp1001.Nombre);
        Assert.Equal("Pérez", emp1001.Apellido);
        Assert.Equal(new DateOnly(2020, 3, 12), emp1001.FechaIngreso);
        Assert.Equal("Producción", emp1001.Area.Nombre);
        Assert.Equal("Operario", emp1001.Rol.Nombre);

        var asistencias1001 = await freshDb.Asistencias
            .Where(a => a.EmpleadoId == emp1001.Id)
            .OrderBy(a => a.Fecha)
            .ToListAsync();
        Assert.Equal(3, asistencias1001.Count);
        Assert.Equal(new DateOnly(2026, 11, 2), asistencias1001[0].Fecha);
        Assert.Equal(new TimeOnly(8, 0), asistencias1001[0].HoraEntrada);
        Assert.Equal(new TimeOnly(17, 0), asistencias1001[0].HoraSalida);
        Assert.Equal(new DateOnly(2026, 11, 3), asistencias1001[1].Fecha);
        Assert.Equal(new TimeOnly(8, 20), asistencias1001[1].HoraEntrada);
        Assert.Equal(new TimeOnly(17, 0), asistencias1001[1].HoraSalida);
        Assert.Equal(new DateOnly(2026, 11, 7), asistencias1001[2].Fecha);
        Assert.Equal(new TimeOnly(8, 0), asistencias1001[2].HoraEntrada);
        Assert.Equal(new TimeOnly(13, 0), asistencias1001[2].HoraSalida);
    }

    [Fact]
    public async Task ReimportarRegistrosXlsxReal_EsIdempotente_Omitiendo12EmpleadosY28Asistencias()
    {
        await using var testDb = await CreateSeededSqliteDbAsync();
        await using var uow = new UnitOfWork(testDb.Context);
        var importService = new ImportacionExcelService(uow, new ClosedXmlExcelImportReader());

        var primera = await importService.ImportarAsync(RegistrosXlsxPath, true, true);
        Assert.True(primera.IsSuccess, primera.Error);
        Assert.Equal(12, primera.Value!.EmpleadosImportados);
        Assert.Equal(28, primera.Value.AsistenciasImportadas);

        var segunda = await importService.ImportarAsync(RegistrosXlsxPath, true, true);
        Assert.True(segunda.IsSuccess, segunda.Error);
        Assert.Equal(0, segunda.Value!.EmpleadosImportados);
        Assert.Equal(12, segunda.Value.EmpleadosOmitidos);
        Assert.Equal(0, segunda.Value.AsistenciasImportadas);
        Assert.Equal(28, segunda.Value.AsistenciasOmitidas);
        Assert.Empty(segunda.Value.Errores);

        await using var freshDb = testDb.CreateFreshContext();
        Assert.Equal(12, await freshDb.Empleados.CountAsync());
        Assert.Equal(28, await freshDb.Asistencias.CountAsync());
    }

    [Fact]
    public async Task LiquidarNoviembre2026ConRegistrosXlsxReal_CalculaValoresExactosParaCasosClave()
    {
        await using var testDb = await CreateSeededSqliteDbAsync();
        await using var uow = new UnitOfWork(testDb.Context);
        var importService = new ImportacionExcelService(uow, new ClosedXmlExcelImportReader());
        var liquidacionService = new LiquidacionService(uow, CrearMotor());

        var importacion = await importService.ImportarAsync(RegistrosXlsxPath, true, true);
        Assert.True(importacion.IsSuccess, importacion.Error);

        var estadoAntes = await liquidacionService.ObtenerEstadoPeriodoAsync(2026, 11);
        Assert.Equal(12, estadoAntes.Count);
        Assert.All(estadoAntes, e => Assert.False(e.YaLiquidado));

        var todosIds = estadoAntes.Select(e => e.EmpleadoId).ToList();
        var liquidacionRes = await liquidacionService.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, todosIds));

        Assert.True(liquidacionRes.IsSuccess, liquidacionRes.Error);
        Assert.NotNull(liquidacionRes.Value);
        Assert.Equal(12, liquidacionRes.Value!.CantidadLiquidadas);
        Assert.Empty(liquidacionRes.Value.Advertencias);

        var porLegajo = liquidacionRes.Value.Liquidaciones.ToDictionary(l => l.Legajo);

        // Legajo 1001: Juan Pérez (Producción / Operario = $900.000)
        // Demoras: 1 (2026-11-03 08:20 -> $3.000), Extras 100%: 5h (2026-11-07 08:00-13:00 -> $45.000), Extras 50%: 0h
        var liq1001 = porLegajo[1001];
        Assert.Equal(900_000m, liq1001.SueldoBase);
        Assert.Equal(74_970m, liq1001.TotalAdicionales);
        Assert.Equal(153_000m, liq1001.TotalDeducciones);
        Assert.Equal(3_000m, liq1001.TotalDescuentosDemoras);
        Assert.Equal(45_000m, liq1001.TotalHorasExtras);
        Assert.Equal(863_970m, liq1001.SueldoNeto);

        var det1001 = (await liquidacionService.ObtenerDetalleAsync(liq1001.Id)).Value!;
        Assert.Contains(det1001.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.DescuentoDemora && d.Cantidad == 1m && d.Importe == 3_000m);
        Assert.Contains(det1001.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras100 && d.Cantidad == 5m && d.Importe == 45_000m);
        Assert.DoesNotContain(det1001.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50);

        // Legajo 1002: María Gómez (Producción / Supervisora = $1.350.000)
        // Demoras: 0 (08:10 no descuenta), Extras 50%: 1h (2026-11-03 18:00 -> $10.125)
        var liq1002 = porLegajo[1002];
        Assert.Equal(1_350_000m, liq1002.SueldoBase);
        Assert.Equal(112_455m, liq1002.TotalAdicionales);
        Assert.Equal(229_500m, liq1002.TotalDeducciones);
        Assert.Equal(0m, liq1002.TotalDescuentosDemoras);
        Assert.Equal(10_125m, liq1002.TotalHorasExtras);
        Assert.Equal(1_243_080m, liq1002.SueldoNeto);

        var det1002 = (await liquidacionService.ObtenerDetalleAsync(liq1002.Id)).Value!;
        Assert.DoesNotContain(det1002.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.DescuentoDemora);
        Assert.Contains(det1002.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50 && d.Cantidad == 1m && d.Importe == 10_125m);

        // Legajo 1007: Diego Sánchez (Producción / Operario = $900.000)
        // Demoras: 1 (08:15 exacto -> $3.000), Extras 50%: 1h (18:00 -> $6.750)
        var liq1007 = porLegajo[1007];
        Assert.Equal(900_000m, liq1007.SueldoBase);
        Assert.Equal(74_970m, liq1007.TotalAdicionales);
        Assert.Equal(153_000m, liq1007.TotalDeducciones);
        Assert.Equal(3_000m, liq1007.TotalDescuentosDemoras);
        Assert.Equal(6_750m, liq1007.TotalHorasExtras);
        Assert.Equal(825_720m, liq1007.SueldoNeto);

        var det1007 = (await liquidacionService.ObtenerDetalleAsync(liq1007.Id)).Value!;
        Assert.Contains(det1007.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.DescuentoDemora && d.Cantidad == 1m && d.Importe == 3_000m);
        Assert.Contains(det1007.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50 && d.Cantidad == 1m && d.Importe == 6_750m);

        // Legajo 1011: Federico Castro (Producción / Operario = $900.000)
        // Demoras: 1 (08:25 -> $3.000), Extras 50%: 0.5h (17:30 -> $3.375)
        var liq1011 = porLegajo[1011];
        Assert.Equal(900_000m, liq1011.SueldoBase);
        Assert.Equal(74_970m, liq1011.TotalAdicionales);
        Assert.Equal(153_000m, liq1011.TotalDeducciones);
        Assert.Equal(3_000m, liq1011.TotalDescuentosDemoras);
        Assert.Equal(3_375m, liq1011.TotalHorasExtras);
        Assert.Equal(822_345m, liq1011.SueldoNeto);

        var det1011 = (await liquidacionService.ObtenerDetalleAsync(liq1011.Id)).Value!;
        Assert.Contains(det1011.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.DescuentoDemora && d.Cantidad == 1m && d.Importe == 3_000m);
        Assert.Contains(det1011.Detalles, d => d.Categoria == CategoriaDetalleLiquidacion.HorasExtras50 && d.Cantidad == 0.5m && d.Importe == 3_375m);

        // Intentar liquidar noviembre 2026 por segunda vez debe devolver Failure
        var segundaLiquidacion = await liquidacionService.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, todosIds));
        Assert.False(segundaLiquidacion.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(segundaLiquidacion.Error));

        // Anular recibo de 1001 y volver a liquidar solo 1001
        var anulacion = await liquidacionService.AnularLiquidacionAsync(liq1001.Id);
        Assert.True(anulacion.IsSuccess, anulacion.Error);

        var estadoTrasAnulacion = await liquidacionService.ObtenerEstadoPeriodoAsync(2026, 11);
        Assert.False(estadoTrasAnulacion.Single(e => e.Legajo == 1001).YaLiquidado);
        Assert.Equal(11, estadoTrasAnulacion.Count(e => e.YaLiquidado));

        var reLiquidacion1001 = await liquidacionService.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [liq1001.EmpleadoId]));
        Assert.True(reLiquidacion1001.IsSuccess, reLiquidacion1001.Error);
        var nueva1001 = Assert.Single(reLiquidacion1001.Value!.Liquidaciones);
        Assert.Equal(863_970m, nueva1001.SueldoNeto);

        var estadoFinal = await liquidacionService.ObtenerEstadoPeriodoAsync(2026, 11);
        Assert.All(estadoFinal, e => Assert.True(e.YaLiquidado));
    }

    [Fact]
    public async Task ReviewFocus_ExcelConFechasYHorasComoTexto_EncabezadosSinTildes_YFilasVacias_ImportaSinErrores()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"infusiones-sintetico-{Guid.NewGuid():N}.xlsx");
        try
        {
            using (var wb = new XLWorkbook())
            {
                var wsEmp = wb.Worksheets.Add("empleados");
                wsEmp.Cell(1, 1).Value = "legajo";
                wsEmp.Cell(1, 2).Value = "dni";
                wsEmp.Cell(1, 3).Value = "nombre";
                wsEmp.Cell(1, 4).Value = "apellido";
                wsEmp.Cell(1, 5).Value = "fecha de ingreso";
                wsEmp.Cell(1, 6).Value = "Area";
                wsEmp.Cell(1, 7).Value = "rol";

                wsEmp.Cell(2, 1).Value = "2001";
                wsEmp.Cell(2, 2).Value = "36111222";
                wsEmp.Cell(2, 3).Value = "Elena";
                wsEmp.Cell(2, 4).Value = "Vega";
                wsEmp.Cell(2, 5).Value = "15/03/2021";
                wsEmp.Cell(2, 6).Value = "Produccion";
                wsEmp.Cell(2, 7).Value = "Operario";

                // 3 filas vacías / con espacios al final
                wsEmp.Cell(3, 1).Value = "";
                wsEmp.Cell(4, 1).Value = "   ";
                wsEmp.Cell(5, 2).Value = "  ";

                var wsIng = wb.Worksheets.Add("Ingreso");
                wsIng.Cell(1, 1).Value = "fecha";
                wsIng.Cell(1, 2).Value = "legajo";
                wsIng.Cell(1, 3).Value = "hora de entrada";
                wsIng.Cell(1, 4).Value = "hora de salida";

                wsIng.Cell(2, 1).Value = "02/11/2026";
                wsIng.Cell(2, 2).Value = "2001";
                wsIng.Cell(2, 3).Value = "08:20";
                wsIng.Cell(2, 4).Value = "17:30";

                // 3 filas vacías / con espacios al final
                wsIng.Cell(3, 1).Value = "";
                wsIng.Cell(4, 1).Value = "   ";
                wsIng.Cell(5, 3).Value = "";

                wb.SaveAs(tempFile);
            }

            await using var testDb = await CreateSeededSqliteDbAsync();
            await using var uow = new UnitOfWork(testDb.Context);
            var importService = new ImportacionExcelService(uow, new ClosedXmlExcelImportReader());

            var resultado = await importService.ImportarAsync(tempFile, true, true);

            Assert.True(resultado.IsSuccess, resultado.Error);
            Assert.Equal(1, resultado.Value!.EmpleadosImportados);
            Assert.Equal(1, resultado.Value.AsistenciasImportadas);
            Assert.Empty(resultado.Value.Errores);

            await using var freshDb = testDb.CreateFreshContext();
            var emp = await freshDb.Empleados.SingleAsync(e => e.Legajo == 2001);
            Assert.Equal(new DateOnly(2021, 3, 15), emp.FechaIngreso);

            var asis = await freshDb.Asistencias.SingleAsync(a => a.EmpleadoId == emp.Id);
            Assert.Equal(new DateOnly(2026, 11, 2), asis.Fecha);
            Assert.Equal(new TimeOnly(8, 20), asis.HoraEntrada);
            Assert.Equal(new TimeOnly(17, 30), asis.HoraSalida);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task ReviewFocus_ExcelSinHojaRequeridaOArchivoInexistente_DevuelveErrorControladoSinExcepcion()
    {
        var reader = new ClosedXmlExcelImportReader();

        // 1. Archivo inexistente
        var rutaInexistente = Path.Combine(Path.GetTempPath(), $"no-existe-{Guid.NewGuid():N}.xlsx");
        var lecturaInexistente = reader.LeerArchivo(rutaInexistente, true, true);
        Assert.Empty(lecturaInexistente.Empleados);
        Assert.Empty(lecturaInexistente.Asistencias);
        Assert.NotEmpty(lecturaInexistente.ErroresLectura);

        await using var testDb = await CreateSeededSqliteDbAsync();
        await using var uow = new UnitOfWork(testDb.Context);
        var importService = new ImportacionExcelService(uow, reader);

        var resInexistente = await importService.ImportarAsync(rutaInexistente, true, true);
        Assert.False(resInexistente.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(resInexistente.Error));

        // 2. Archivo sin hojas requeridas y archivo con columna faltante
        var tempSinHoja = Path.Combine(Path.GetTempPath(), $"sin-hoja-{Guid.NewGuid():N}.xlsx");
        var tempSinColumna = Path.Combine(Path.GetTempPath(), $"sin-col-{Guid.NewGuid():N}.xlsx");
        var tempCorrupto = Path.Combine(Path.GetTempPath(), $"corrupto-{Guid.NewGuid():N}.xlsx");
        try
        {
            using (var wb = new XLWorkbook())
            {
                wb.Worksheets.Add("Resumen");
                wb.SaveAs(tempSinHoja);
            }

            var lecturaSinHoja = reader.LeerArchivo(tempSinHoja, true, true);
            Assert.Empty(lecturaSinHoja.Empleados);
            Assert.Empty(lecturaSinHoja.Asistencias);
            Assert.Contains(lecturaSinHoja.ErroresLectura, e => e.Contains("Empleados", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(lecturaSinHoja.ErroresLectura, e => e.Contains("Ingreso", StringComparison.OrdinalIgnoreCase));

            var resSinHoja = await importService.ImportarAsync(tempSinHoja, true, true);
            Assert.False(resSinHoja.IsSuccess);

            using (var wb = new XLWorkbook())
            {
                var ws = wb.Worksheets.Add("Empleados");
                ws.Cell(1, 1).Value = "Legajo";
                ws.Cell(1, 2).Value = "DNI";
                ws.Cell(1, 3).Value = "Nombre";
                ws.Cell(1, 4).Value = "Apellido";
                ws.Cell(1, 5).Value = "Fecha de ingreso";
                ws.Cell(1, 6).Value = "Area";
                // Falta columna "Rol"
                ws.Cell(2, 1).Value = 1001;
                wb.SaveAs(tempSinColumna);
            }

            var lecturaSinCol = reader.LeerArchivo(tempSinColumna, true, false);
            Assert.Empty(lecturaSinCol.Empleados);
            Assert.Contains(lecturaSinCol.ErroresLectura, e => e.Contains("Rol", StringComparison.OrdinalIgnoreCase));

            await File.WriteAllTextAsync(tempCorrupto, "contenido que no es un archivo xlsx valido");
            var lecturaCorrupto = reader.LeerArchivo(tempCorrupto, true, true);
            Assert.Empty(lecturaCorrupto.Empleados);
            Assert.Empty(lecturaCorrupto.Asistencias);
            Assert.NotEmpty(lecturaCorrupto.ErroresLectura);

            var resCorrupto = await importService.ImportarAsync(tempCorrupto, true, true);
            Assert.False(resCorrupto.IsSuccess);
        }
        finally
        {
            if (File.Exists(tempSinHoja)) File.Delete(tempSinHoja);
            if (File.Exists(tempSinColumna)) File.Delete(tempSinColumna);
            if (File.Exists(tempCorrupto)) File.Delete(tempCorrupto);
        }
    }

    [Fact]
    public void DependencyInjection_RegistraIExcelImportReaderComoClosedXmlExcelImportReader()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddInfrastructure("Server=(localdb)\\MSSQLLocalDB;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;");

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = false
        });

        using var scope = provider.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IExcelImportReader>();
        var importService = scope.ServiceProvider.GetRequiredService<IImportacionExcelService>();

        Assert.IsType<ClosedXmlExcelImportReader>(reader);
        Assert.NotNull(importService);
    }

    private sealed class SqliteTestDb : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<AppDbContext> _options;

        public AppDbContext Context { get; }

        public SqliteTestDb(SqliteConnection connection, DbContextOptions<AppDbContext> options, AppDbContext context)
        {
            _connection = connection;
            _options = options;
            Context = context;
        }

        public AppDbContext CreateFreshContext() => new(_options);

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
