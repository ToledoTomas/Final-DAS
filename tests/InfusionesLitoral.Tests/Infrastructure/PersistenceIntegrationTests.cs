using System.Reflection;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Services;
using InfusionesLitoral.Infrastructure;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.Tests.Infrastructure;

public class PersistenceIntegrationTests
{
    private static async Task<SqliteTestDb> CreateSqliteDbAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        await using (var pragmaCmd = connection.CreateCommand())
        {
            pragmaCmd.CommandText = "PRAGMA foreign_keys = ON;";
            await pragmaCmd.ExecuteNonQueryAsync();
        }

        await using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "PRAGMA foreign_keys;";
            var enabled = Convert.ToInt64(await checkCmd.ExecuteScalarAsync());
            Assert.Equal(1L, enabled);
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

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
    public async Task DataSeeder_EjecutadoDosVeces_EsIdempotenteYCrea5Areas8Roles5ConceptosYFeriados2026()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        await DataSeeder.SeedAsync(db);
        await DataSeeder.SeedAsync(db);

        var areas = await db.Areas.OrderBy(a => a.Nombre).ToListAsync();
        Assert.Equal(5, areas.Count);
        Assert.Contains(areas, a => a.Nombre == "Producción");
        Assert.Contains(areas, a => a.Nombre == "Administración");
        Assert.Contains(areas, a => a.Nombre == "Logística");
        Assert.Contains(areas, a => a.Nombre == "Mantenimiento");
        Assert.Contains(areas, a => a.Nombre == "Control de calidad");

        var roles = await db.Roles.Include(r => r.Area).ToListAsync();
        Assert.Equal(8, roles.Count);
        Assert.Contains(roles, r => r.Area!.Nombre == "Producción" && r.Nombre == "Operario" && r.SueldoBase == 900_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Producción" && r.Nombre == "Supervisora" && r.SueldoBase == 1_350_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Logística" && r.Nombre == "Operario" && r.SueldoBase == 880_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Logística" && r.Nombre == "Supervisora" && r.SueldoBase == 1_300_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Mantenimiento" && r.Nombre == "Técnico" && r.SueldoBase == 1_100_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Administración" && r.Nombre == "Analista" && r.SueldoBase == 1_150_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Control de calidad" && r.Nombre == "Inspectora" && r.SueldoBase == 1_050_000m);
        Assert.Contains(roles, r => r.Area!.Nombre == "Control de calidad" && r.Nombre == "Supervisora" && r.SueldoBase == 1_350_000m);

        var conceptos = await db.ConceptosSalariales.ToListAsync();
        Assert.Equal(5, conceptos.Count);
        Assert.Contains(conceptos, c => c.Nombre == "Jubilación" && c.Tipo == TipoConcepto.Deduccion && c.TipoCalculo == TipoCalculoConcepto.Porcentaje && c.Valor == 11m && c.EsGlobal);
        Assert.Contains(conceptos, c => c.Nombre == "Obra Social" && c.Tipo == TipoConcepto.Deduccion && c.TipoCalculo == TipoCalculoConcepto.Porcentaje && c.Valor == 3m && c.EsGlobal);
        Assert.Contains(conceptos, c => c.Nombre == "Ley 19.032 (PAMI)" && c.Tipo == TipoConcepto.Deduccion && c.TipoCalculo == TipoCalculoConcepto.Porcentaje && c.Valor == 3m && c.EsGlobal);
        Assert.Contains(conceptos, c => c.Nombre == "Presentismo" && c.Tipo == TipoConcepto.Adicional && c.TipoCalculo == TipoCalculoConcepto.Porcentaje && c.Valor == 8.33m && c.EsGlobal);
        Assert.Contains(conceptos, c => c.Nombre == "Viáticos" && c.Tipo == TipoConcepto.Adicional && c.TipoCalculo == TipoCalculoConcepto.MontoFijo && c.Valor == 50_000m && !c.EsGlobal);

        var feriados = await db.Feriados.ToListAsync();
        Assert.True(feriados.Count >= 12);
        Assert.Equal(feriados.Select(f => f.Fecha).Distinct().Count(), feriados.Count);
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 1, 1));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 3, 24));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 4, 2));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 5, 1));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 5, 25));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 6, 20));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 7, 9));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 8, 17));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 10, 12));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 11, 20) && f.Descripcion.Contains("Soberanía", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 12, 8));
        Assert.Contains(feriados, f => f.Fecha == new DateOnly(2026, 12, 25));
    }

    [Fact]
    public async Task DataSeeder_BaseConCatalogosModificados_NoResucitaFeriadoEliminadoNiDuplicaRenombrados()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        await DataSeeder.SeedAsync(db);

        var feriadoSoberania = await db.Feriados.SingleAsync(f => f.Fecha == new DateOnly(2026, 11, 20));
        db.Feriados.Remove(feriadoSoberania);

        var areaProduccion = await db.Areas.SingleAsync(a => a.Nombre == "Producción");
        areaProduccion.ActualizarNombre("Planta Producción");

        var conceptoViaticos = await db.ConceptosSalariales.SingleAsync(c => c.Nombre == "Viáticos");
        conceptoViaticos.Actualizar(
            "Viáticos Planta",
            conceptoViaticos.Tipo,
            conceptoViaticos.TipoCalculo,
            conceptoViaticos.Valor,
            conceptoViaticos.EsGlobal);

        await db.SaveChangesAsync();

        await using var restartDb = testDb.CreateFreshContext();
        await DataSeeder.SeedAsync(restartDb);

        await using var verifyDb = testDb.CreateFreshContext();
        Assert.False(await verifyDb.Feriados.AnyAsync(f => f.Fecha == new DateOnly(2026, 11, 20)));
        Assert.Equal(11, await verifyDb.Feriados.CountAsync());
        Assert.Equal(5, await verifyDb.Areas.CountAsync());
        Assert.False(await verifyDb.Areas.AnyAsync(a => a.Nombre == "Producción"));
        Assert.True(await verifyDb.Areas.AnyAsync(a => a.Nombre == "Planta Producción"));
        Assert.Equal(5, await verifyDb.ConceptosSalariales.CountAsync());
        Assert.False(await verifyDb.ConceptosSalariales.AnyAsync(c => c.Nombre == "Viáticos"));
        Assert.True(await verifyDb.ConceptosSalariales.AnyAsync(c => c.Nombre == "Viáticos Planta"));
        Assert.Equal(8, await verifyDb.Roles.CountAsync());
    }

    [Fact]
    public async Task Rol_MismoNombreEnDistintasAreas_Persiste_YMismoNombreEnMismaArea_LanzaDbUpdateException()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        var prod = new Area("Producción");
        var log = new Area("Logística");
        db.Areas.AddRange(prod, log);
        await db.SaveChangesAsync();

        var opProd = new Rol("Operario", prod, 900_000m);
        var opLog = new Rol("Operario", log, 880_000m);
        db.Roles.AddRange(opProd, opLog);
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.Roles.CountAsync(r => r.Nombre == "Operario"));

        var opProdDuplicado = new Rol("Operario", prod, 950_000m);
        db.Roles.Add(opProdDuplicado);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ReviewFocus_Empleado_FkCompuestaAreaRol_RechazaRolDeOtraAreaEnBaseDeDatos()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        var areaProd = new Area("Producción");
        var areaLog = new Area("Logística");
        db.Areas.AddRange(areaProd, areaLog);
        await db.SaveChangesAsync();

        var rolProd = new Rol("Operario", areaProd, 900_000m);
        var rolLog = new Rol("Operario", areaLog, 880_000m);
        db.Roles.AddRange(rolProd, rolLog);
        await db.SaveChangesAsync();

        // 1. Inserción directa SQL con AreaId=areaProd.Id y RolId=rolLog.Id debe violar FK compuesta Roles(Id, AreaId)
        var sqlEx = await Assert.ThrowsAsync<SqliteException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Empleados (Legajo, Dni, Nombre, Apellido, FechaIngreso, AreaId, RolId, Activo)
                VALUES (1001, '30111222', 'Juan', 'Pérez', '2024-01-10', {areaProd.Id}, {rolLog.Id}, 1);
                """));
        Assert.Contains("FOREIGN KEY", sqlEx.Message, StringComparison.OrdinalIgnoreCase);

        // 2. Inserción vía EF Core sorteando la validación del constructor debe fallar al guardar con DbUpdateException
        var empleadoInvalido = (Empleado)Activator.CreateInstance(typeof(Empleado), nonPublic: true)!;
        SetProperty(empleadoInvalido, nameof(Empleado.Legajo), 1002);
        SetProperty(empleadoInvalido, nameof(Empleado.Dni), "30222333");
        SetProperty(empleadoInvalido, nameof(Empleado.Nombre), "Ana");
        SetProperty(empleadoInvalido, nameof(Empleado.Apellido), "Gómez");
        SetProperty(empleadoInvalido, nameof(Empleado.FechaIngreso), new DateOnly(2024, 2, 1));
        SetProperty(empleadoInvalido, nameof(Empleado.AreaId), areaProd.Id);
        SetProperty(empleadoInvalido, nameof(Empleado.RolId), rolLog.Id);
        SetProperty(empleadoInvalido, nameof(Empleado.Activo), true);

        await using var contextEf = testDb.CreateFreshContext();
        contextEf.Empleados.Add(empleadoInvalido);
        var efEx = await Assert.ThrowsAsync<DbUpdateException>(() => contextEf.SaveChangesAsync());
        Assert.IsType<SqliteException>(efEx.InnerException);

        // 3. Combinación válida sí persiste
        await using var contextValido = testDb.CreateFreshContext();
        var areaDb = await contextValido.Areas.SingleAsync(a => a.Id == areaProd.Id);
        var rolDb = await contextValido.Roles.SingleAsync(r => r.Id == rolProd.Id);
        contextValido.Empleados.Add(new Empleado(1003, "30333444", "Luis", "Martínez", new DateOnly(2024, 3, 1), areaDb, rolDb));
        await contextValido.SaveChangesAsync();

        Assert.Equal(1, await contextValido.Empleados.CountAsync());
    }

    [Fact]
    public async Task Liquidacion_IndiceUnicoEmpleadoAnioMes_RechazaDuplicadoEnBaseDeDatos()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        var area = new Area("Producción");
        db.Areas.Add(area);
        await db.SaveChangesAsync();

        var rol = new Rol("Operario", area, 900_000m);
        db.Roles.Add(rol);
        await db.SaveChangesAsync();

        var emp = new Empleado(1001, "28456789", "Juan", "Pérez", new DateOnly(2022, 1, 10), area, rol);
        db.Empleados.Add(emp);
        await db.SaveChangesAsync();

        var liq1 = CrearLiquidacionBasica(emp.Id, 2026, 11, area.Nombre, rol.Nombre, rol.SueldoBase);
        db.Liquidaciones.Add(liq1);
        await db.SaveChangesAsync();

        var liqDuplicada = CrearLiquidacionBasica(emp.Id, 2026, 11, area.Nombre, rol.Nombre, rol.SueldoBase);
        db.Liquidaciones.Add(liqDuplicada);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        // Otro período para el mismo empleado sí se permite
        await using var freshDb = testDb.CreateFreshContext();
        freshDb.Liquidaciones.Add(CrearLiquidacionBasica(emp.Id, 2026, 12, area.Nombre, rol.Nombre, rol.SueldoBase));
        await freshDb.SaveChangesAsync();

        Assert.Equal(2, await freshDb.Liquidaciones.CountAsync());
    }

    [Fact]
    public async Task ReviewFocus_UnitOfWork_RollbackRevierteLiquidacionYDetallesParciales()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        var area = new Area("Producción");
        db.Areas.Add(area);
        await db.SaveChangesAsync();

        var rol = new Rol("Operario", area, 900_000m);
        db.Roles.Add(rol);
        await db.SaveChangesAsync();

        var emp1 = new Empleado(1001, "28456789", "Juan", "Pérez", new DateOnly(2022, 1, 10), area, rol);
        var emp2 = new Empleado(1002, "30123456", "María", "Gómez", new DateOnly(2022, 2, 10), area, rol);
        db.Empleados.AddRange(emp1, emp2);
        await db.SaveChangesAsync();

        await using var uow = new UnitOfWork(db);

        // Rollback sin transacción activa no debe lanzar excepción
        await uow.RollbackTransactionAsync();

        await uow.BeginTransactionAsync();

        // Primer empleado se guarda exitosamente dentro de la transacción
        var liq1 = CrearLiquidacionBasica(emp1.Id, 2026, 11, area.Nombre, rol.Nombre, rol.SueldoBase);
        await uow.Liquidaciones.AddAsync(liq1);
        await uow.SaveChangesAsync();

        // Segundo intento provoca fallo de integridad (duplicado de emp1 en 2026-11)
        var liqFallida = CrearLiquidacionBasica(emp1.Id, 2026, 11, area.Nombre, rol.Nombre, rol.SueldoBase);
        await uow.Liquidaciones.AddAsync(liqFallida);
        await Assert.ThrowsAsync<DbUpdateException>(() => uow.SaveChangesAsync());

        await uow.RollbackTransactionAsync();

        // Verificamos desde un DbContext fresco en la misma conexión SQLite que NO quedó ninguna fila parcial
        await using var verificationDb = testDb.CreateFreshContext();
        Assert.Equal(0, await verificationDb.Liquidaciones.CountAsync());
        Assert.Equal(0, await verificationDb.LiquidacionDetalles.CountAsync());

        // Y que después de un rollback limpio el UoW permite iniciar y confirmar una nueva transacción para emp1 y emp2
        await uow.BeginTransactionAsync();
        await uow.Liquidaciones.AddRangeAsync(
        [
            CrearLiquidacionBasica(emp1.Id, 2026, 11, area.Nombre, rol.Nombre, rol.SueldoBase),
            CrearLiquidacionBasica(emp2.Id, 2026, 11, area.Nombre, rol.Nombre, rol.SueldoBase)
        ]);
        await uow.SaveChangesAsync();
        await uow.CommitTransactionAsync();

        await using var verificationAfterCommit = testDb.CreateFreshContext();
        Assert.Equal(2, await verificationAfterCommit.Liquidaciones.CountAsync());
        Assert.Equal(2, await verificationAfterCommit.LiquidacionDetalles.CountAsync());
    }

    [Fact]
    public async Task ReviewFocus_EditarSueldoBaseDeRolYDesactivarConcepto_NoModificaLiquidacionHistoricaPersistida()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;

        var area = new Area("Producción");
        db.Areas.Add(area);
        await db.SaveChangesAsync();

        var rol = new Rol("Operario", area, 900_000m);
        db.Roles.Add(rol);
        await db.SaveChangesAsync();

        var emp = new Empleado(1001, "28456789", "Juan", "Pérez", new DateOnly(2021, 5, 1), area, rol);
        db.Empleados.Add(emp);

        var presentismo = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 8.33m, esGlobal: true);
        var viaticos = new ConceptoSalarial("Viáticos", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 50_000m, esGlobal: false);
        var jubilacion = new ConceptoSalarial("Jubilación", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 11m, esGlobal: true);
        db.ConceptosSalariales.AddRange(presentismo, viaticos, jubilacion);
        await db.SaveChangesAsync();

        emp.AgregarConcepto(viaticos);
        await db.SaveChangesAsync();

        await using var uow = new UnitOfWork(db);
        var service = new LiquidacionService(uow, CrearMotor());

        var resultado = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp.Id]));
        Assert.True(resultado.IsSuccess);
        int liquidacionId = resultado.Value!.Liquidaciones[0].Id;

        decimal netoOriginal = resultado.Value.Liquidaciones[0].SueldoNeto;
        Assert.Equal(900_000m + 74_970m + 50_000m - 99_000m, netoOriginal);

        // Modificamos datos maestros: sueldo base del rol, nombre del rol/área, y valor + estado de conceptos
        var rolService = new RolService(uow);
        var areaService = new AreaService(uow);
        var conceptoService = new ConceptoSalarialService(uow);

        Assert.True((await rolService.ActualizarAsync(new ActualizarRolDto(rol.Id, "Operario Senior", area.Id, 1_500_000m))).IsSuccess);
        Assert.True((await areaService.ActualizarAsync(new ActualizarAreaDto(area.Id, "Planta Industrial"))).IsSuccess);
        Assert.True((await conceptoService.ActualizarAsync(new ActualizarConceptoDto(viaticos.Id, "Viáticos Modificados", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 120_000m, false))).IsSuccess);
        Assert.True((await conceptoService.CambiarEstadoAsync(viaticos.Id, false)).IsSuccess);
        Assert.True((await conceptoService.CambiarEstadoAsync(presentismo.Id, false)).IsSuccess);

        // Leer desde un contexto fresco para confirmar que en BD el recibo histórico sigue intacto
        await using var freshDb = testDb.CreateFreshContext();
        await using var freshUow = new UnitOfWork(freshDb);
        var detalleHistorico = await freshUow.Liquidaciones.GetByIdWithDetallesAsync(liquidacionId);

        Assert.NotNull(detalleHistorico);
        Assert.Equal("Producción", detalleHistorico!.AreaNombre);
        Assert.Equal("Operario", detalleHistorico.RolNombre);
        Assert.Equal(900_000m, detalleHistorico.SueldoBase);
        Assert.Equal(124_970m, detalleHistorico.TotalAdicionales);
        Assert.Equal(99_000m, detalleHistorico.TotalDeducciones);
        Assert.Equal(netoOriginal, detalleHistorico.SueldoNeto);
        Assert.Contains(detalleHistorico.Detalles, d => d.Descripcion == "Sueldo base - Operario" && d.Importe == 900_000m);
        Assert.Contains(detalleHistorico.Detalles, d => d.Descripcion == "Viáticos" && d.Importe == 50_000m);
        Assert.Contains(detalleHistorico.Detalles, d => d.Descripcion == "Presentismo" && d.Importe == 74_970m);
    }

    [Fact]
    public async Task EmpleadoService_AsignarConceptosYActualizarEnSqlite_ReconciliaSinConflictosDeTracking()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;
        await DataSeeder.SeedAsync(db);

        var prod = await db.Areas.SingleAsync(a => a.Nombre == "Producción");
        var operario = await db.Roles.SingleAsync(r => r.AreaId == prod.Id && r.Nombre == "Operario");
        var viaticos = await db.ConceptosSalariales.SingleAsync(c => c.Nombre == "Viáticos");
        var bonoExtra = new ConceptoSalarial("Bono Turno", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 25_000m, esGlobal: false);
        db.ConceptosSalariales.Add(bonoExtra);
        await db.SaveChangesAsync();

        await using var uow = new UnitOfWork(db);
        var empService = new EmpleadoService(uow);

        var creado = await empService.CrearAsync(new CrearEmpleadoDto(
            1050, "34555666", "Carlos", "Gómez", new DateOnly(2024, 6, 1), prod.Id, operario.Id));
        Assert.True(creado.IsSuccess);
        int empId = creado.Value!.Id;

        // Asignar inicialmente [Viáticos]
        Assert.True((await empService.AsignarConceptosAsync(empId, [viaticos.Id])).IsSuccess);

        // Reemplazar manteniendo [Viáticos] y agregando [Bono Turno]
        Assert.True((await empService.AsignarConceptosAsync(empId, [viaticos.Id, bonoExtra.Id])).IsSuccess);

        // Reemplazar quitando [Viáticos] y dejando solo [Bono Turno]
        Assert.True((await empService.AsignarConceptosAsync(empId, [bonoExtra.Id])).IsSuccess);

        await using var freshDb = testDb.CreateFreshContext();
        await using var freshUow = new UnitOfWork(freshDb);
        var empRecargado = await freshUow.Empleados.GetByIdWithDetailsAsync(empId);
        Assert.NotNull(empRecargado);
        var asignado = Assert.Single(empRecargado!.ConceptosAsignados);
        Assert.Equal(bonoExtra.Id, asignado.ConceptoSalarialId);
    }

    [Fact]
    public async Task Repositorios_ConsultasUnicidadYFiltros_TraducenCorrectamenteEnSqlite()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;
        await DataSeeder.SeedAsync(db);

        await using var uow = new UnitOfWork(db);
        var prod = await db.Areas.SingleAsync(a => a.Nombre == "Producción");
        var operario = await db.Roles.SingleAsync(r => r.AreaId == prod.Id && r.Nombre == "Operario");

        Assert.True(await uow.Areas.ExistsByNombreAsync("  producción "));
        Assert.False(await uow.Areas.ExistsByNombreAsync("producción", excluirId: prod.Id));
        Assert.True(await uow.Roles.ExistsByAreaAndNombreAsync(prod.Id, " OPERARIO "));
        Assert.False(await uow.Roles.ExistsByAreaAndNombreAsync(prod.Id, "operario", excluirId: operario.Id));
        Assert.True(await uow.ConceptosSalariales.ExistsByNombreAsync("  jubilación "));

        var emp = new Empleado(1001, "28456789", "Juan", "Pérez", new DateOnly(2023, 1, 10), prod, operario);
        await uow.Empleados.AddAsync(emp);
        await uow.SaveChangesAsync();

        await uow.Asistencias.AddRangeAsync(
        [
            new Asistencia(emp.Id, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0)),
            new Asistencia(emp.Id, new DateOnly(2026, 10, 31), new TimeOnly(8, 0), new TimeOnly(17, 0))
        ]);
        await uow.SaveChangesAsync();

        Assert.Single(await uow.Empleados.GetAllWithDetailsAsync(prod.Id, "juan pérez", soloActivos: true));
        Assert.Single(await uow.Empleados.GetAllWithDetailsAsync(null, "28456", soloActivos: true));
        Assert.Single(await uow.Empleados.GetAllWithDetailsAsync(null, "1001", soloActivos: true));
        Assert.True(await uow.Areas.HasActiveRolesOrEmployeesAsync(prod.Id));
        Assert.True(await uow.Roles.HasActiveEmployeesAsync(operario.Id));
        Assert.True(await uow.Roles.HasAnyEmployeesAsync(operario.Id));

        var asistenciasNov = await uow.Asistencias.GetByEmpleadosYPeriodoAsync([emp.Id], 2026, 11);
        Assert.Single(asistenciasNov);
        Assert.Equal(new DateOnly(2026, 11, 2), asistenciasNov[0].Fecha);
    }

    [Fact]
    public async Task RolServiceYEmpleadoService_CambiarAreaDeRolSinEmpleados_YReasignarPuestoDeEmpleado_PersistenEnSqlite()
    {
        await using var testDb = await CreateSqliteDbAsync();
        var db = testDb.Context;
        await DataSeeder.SeedAsync(db);

        await using var uow = new UnitOfWork(db);
        var rolService = new RolService(uow);
        var empService = new EmpleadoService(uow);

        var prod = await db.Areas.SingleAsync(a => a.Nombre == "Producción");
        var log = await db.Areas.SingleAsync(a => a.Nombre == "Logística");
        var operarioProd = await db.Roles.SingleAsync(r => r.AreaId == prod.Id && r.Nombre == "Operario");
        var operarioLog = await db.Roles.SingleAsync(r => r.AreaId == log.Id && r.Nombre == "Operario");

        // Rol nuevo sin empleados puede cambiar de área
        var nuevoRolRes = await rolService.CrearAsync(new CrearRolDto("Auxiliar", prod.Id, 800_000m));
        Assert.True(nuevoRolRes.IsSuccess);

        var cambiarAreaRes = await rolService.ActualizarAsync(
            new ActualizarRolDto(nuevoRolRes.Value!.Id, "Auxiliar", log.Id, 820_000m));
        Assert.True(cambiarAreaRes.IsSuccess);
        Assert.Equal(log.Id, cambiarAreaRes.Value!.AreaId);

        // Empleado puede cambiar de (Área, Rol) válidos
        var creadoEmp = await empService.CrearAsync(new CrearEmpleadoDto(
            1099, "39111222", "Lucía", "Díaz", new DateOnly(2024, 7, 1), prod.Id, operarioProd.Id));
        Assert.True(creadoEmp.IsSuccess);

        var reasignado = await empService.ActualizarAsync(new ActualizarEmpleadoDto(
            creadoEmp.Value!.Id, "39111222", "Lucía", "Díaz", new DateOnly(2024, 7, 1), log.Id, operarioLog.Id));
        Assert.True(reasignado.IsSuccess);
        Assert.Equal(log.Id, reasignado.Value!.AreaId);
        Assert.Equal(operarioLog.Id, reasignado.Value.RolId);

        await using var freshDb = testDb.CreateFreshContext();
        var rolPersistido = await freshDb.Roles.SingleAsync(r => r.Id == nuevoRolRes.Value.Id);
        Assert.Equal(log.Id, rolPersistido.AreaId);
        Assert.Equal(820_000m, rolPersistido.SueldoBase);

        var empPersistido = await freshDb.Empleados.SingleAsync(e => e.Id == creadoEmp.Value.Id);
        Assert.Equal(log.Id, empPersistido.AreaId);
        Assert.Equal(operarioLog.Id, empPersistido.RolId);
    }

    [Fact]
    public void DependencyInjection_RegistraServiciosYRepositoriosSinErrores()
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
        var sp = scope.ServiceProvider;

        Assert.NotNull(sp.GetRequiredService<AppDbContext>());
        Assert.NotNull(sp.GetRequiredService<IUnitOfWork>());
        Assert.NotNull(sp.GetRequiredService<IAreaRepository>());
        Assert.NotNull(sp.GetRequiredService<IRolRepository>());
        Assert.NotNull(sp.GetRequiredService<IEmpleadoRepository>());
        Assert.NotNull(sp.GetRequiredService<IConceptoSalarialRepository>());
        Assert.NotNull(sp.GetRequiredService<IAsistenciaRepository>());
        Assert.NotNull(sp.GetRequiredService<IFeriadoRepository>());
        Assert.NotNull(sp.GetRequiredService<ILiquidacionRepository>());
        Assert.NotNull(sp.GetRequiredService<MotorLiquidacion>());
        Assert.NotNull(sp.GetRequiredService<IAreaService>());
        Assert.NotNull(sp.GetRequiredService<IRolService>());
        Assert.NotNull(sp.GetRequiredService<IEmpleadoService>());
        Assert.NotNull(sp.GetRequiredService<IConceptoSalarialService>());
        Assert.NotNull(sp.GetRequiredService<IFeriadoService>());
        Assert.NotNull(sp.GetRequiredService<ILiquidacionService>());
    }

    private static Liquidacion CrearLiquidacionBasica(
        int empleadoId,
        int anio,
        int mes,
        string areaNombre,
        string rolNombre,
        decimal sueldoBase)
    {
        return new Liquidacion(
            empleadoId,
            anio,
            mes,
            new DateTime(anio, mes, 28, 12, 0, 0),
            areaNombre,
            rolNombre,
            sueldoBase,
            [
                new LiquidacionDetalle(
                    $"Sueldo base - {rolNombre}",
                    CategoriaDetalleLiquidacion.SueldoBase,
                    null,
                    null,
                    sueldoBase)
            ]);
    }

    private static void SetProperty<T>(T target, string propertyName, object? value)
    {
        var prop = typeof(T).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        prop.SetValue(target, value);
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
