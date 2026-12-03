using System.Reflection;
using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Entities;

namespace InfusionesLitoral.Tests.Application;

public class ImportacionExcelServiceTests
{
    private static async Task<(Area Prod, Area Log, Area Admin, Rol OpProd, Rol OpLog, Rol AnalistaAdmin)>
        SembrarEstructuraAsync(TransactionalInMemoryUnitOfWork uow)
    {
        var prod = new Area("Producción");
        var log = new Area("Logística");
        var admin = new Area("Administración");
        await uow.Areas.AddAsync(prod);
        await uow.Areas.AddAsync(log);
        await uow.Areas.AddAsync(admin);
        await uow.SaveChangesAsync();

        var opProd = new Rol("Operario", prod, 900_000m);
        var opLog = new Rol("Operario", log, 880_000m);
        var analistaAdmin = new Rol("Analista", admin, 1_150_000m);
        await uow.Roles.AddAsync(opProd);
        await uow.Roles.AddAsync(opLog);
        await uow.Roles.AddAsync(analistaAdmin);
        await uow.SaveChangesAsync();

        return (prod, log, admin, opProd, opLog, analistaAdmin);
    }

    [Fact]
    public async Task Importar_EmpleadosYAsistencias_ProcesaEmpleadosPrimeroYLuegoAsistenciasEnTransaccion()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (prod, log, _, opProd, opLog, _) = await SembrarEstructuraAsync(uow);

        var data = new ExcelImportData(
            Empleados:
            [
                // Nombres de área/rol con espacios y sin tildes para verificar TextNormalizer
                new ExcelEmpleadoRow(2, 1001, "28456789", "Juan", "Pérez", new DateOnly(2020, 3, 12), " produccion ", "operario"),
                new ExcelEmpleadoRow(3, 1005, "33876543", "Martín", "López", new DateOnly(2022, 11, 22), "LOGISTICA", "  Operario  ")
            ],
            Asistencias:
            [
                new ExcelAsistenciaRow(2, 1001, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0)),
                new ExcelAsistenciaRow(3, 1005, new DateOnly(2026, 11, 2), new TimeOnly(8, 20), new TimeOnly(17, 0))
            ],
            ErroresLectura: Array.Empty<string>());

        var reader = new StubExcelImportReader(data);
        var service = new ImportacionExcelService(uow, reader);

        var resultado = await service.ImportarAsync("Registros.xlsx", importarEmpleados: true, importarAsistencias: true);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(2, resultado.Value!.EmpleadosImportados);
        Assert.Equal(0, resultado.Value.EmpleadosOmitidos);
        Assert.Equal(2, resultado.Value.AsistenciasImportadas);
        Assert.Equal(0, resultado.Value.AsistenciasOmitidas);
        Assert.Empty(resultado.Value.Errores);

        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(1, uow.CommitTransactionCount);
        Assert.Equal(0, uow.RollbackTransactionCount);
        // Al menos 1 SaveChanges para obtener Employee.Id antes de guardar Asistencias
        Assert.True(uow.SaveChangesCount >= 2);

        var emp1001 = await uow.Empleados.GetByLegajoAsync(1001);
        var emp1005 = await uow.Empleados.GetByLegajoAsync(1005);
        Assert.NotNull(emp1001);
        Assert.NotNull(emp1005);
        Assert.True(emp1001!.Id > 0);
        Assert.True(emp1005!.Id > 0);
        Assert.Equal(prod.Id, emp1001.AreaId);
        Assert.Equal(opProd.Id, emp1001.RolId);
        Assert.Equal(log.Id, emp1005.AreaId);
        Assert.Equal(opLog.Id, emp1005.RolId);

        var asistencias = await service.ListarAsistenciasAsync(2026, 11);
        Assert.Equal(2, asistencias.Count);
        Assert.Contains(asistencias, a => a.EmpleadoId == emp1001.Id && a.Legajo == 1001);
        Assert.Contains(asistencias, a => a.EmpleadoId == emp1005.Id && a.Legajo == 1005);

        var asistenciasEmp1001 = await service.ListarAsistenciasAsync(2026, 11, emp1001.Id);
        var unica1001 = Assert.Single(asistenciasEmp1001);
        Assert.Equal(emp1001.Id, unica1001.EmpleadoId);
    }

    [Fact]
    public async Task Importar_LegajoExistenteYAsistenciaDuplicada_OmiteSinErrorYCuentaOmitidos()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (prod, _, _, opProd, _, _) = await SembrarEstructuraAsync(uow);

        var existente = new Empleado(1001, "28456789", "Juan", "Pérez", new DateOnly(2020, 3, 12), prod, opProd);
        await uow.Empleados.AddAsync(existente);
        await uow.SaveChangesAsync();

        await uow.Asistencias.AddAsync(new Asistencia(existente.Id, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0)));
        await uow.SaveChangesAsync();

        var data = new ExcelImportData(
            Empleados:
            [
                // Legajo 1001 ya existe en BD -> debe omitirse sin error
                new ExcelEmpleadoRow(2, 1001, "28456789", "Juan", "Pérez", new DateOnly(2020, 3, 12), "Producción", "Operario"),
                // Legajo 1002 nuevo -> debe importarse
                new ExcelEmpleadoRow(3, 1002, "30123456", "María", "Gómez", new DateOnly(2019, 6, 5), "Producción", "Operario")
            ],
            Asistencias:
            [
                // Duplicada contra BD
                new ExcelAsistenciaRow(2, 1001, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0)),
                // Nueva para 1002
                new ExcelAsistenciaRow(3, 1002, new DateOnly(2026, 11, 2), new TimeOnly(8, 10), new TimeOnly(17, 0)),
                // Duplicada dentro del mismo lote Excel -> debe omitirse sin error
                new ExcelAsistenciaRow(4, 1002, new DateOnly(2026, 11, 2), new TimeOnly(8, 15), new TimeOnly(17, 30)),
                // Nueva para 1002 otro día
                new ExcelAsistenciaRow(5, 1002, new DateOnly(2026, 11, 3), new TimeOnly(8, 0), new TimeOnly(18, 0))
            ],
            ErroresLectura: Array.Empty<string>());

        var service = new ImportacionExcelService(uow, new StubExcelImportReader(data));
        var resultado = await service.ImportarAsync("Registros.xlsx", true, true);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(1, resultado.Value!.EmpleadosImportados);
        Assert.Equal(1, resultado.Value.EmpleadosOmitidos);
        Assert.Equal(2, resultado.Value.AsistenciasImportadas);
        Assert.Equal(2, resultado.Value.AsistenciasOmitidas);
        Assert.Empty(resultado.Value.Errores);
    }

    [Fact]
    public async Task Importar_AreaORolInexistente_DniDuplicado_OLegajoDesconocido_ReportaNumeroDeFilaEImportaFilasValidas()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        await SembrarEstructuraAsync(uow);

        var data = new ExcelImportData(
            Empleados:
            [
                new ExcelEmpleadoRow(2, 1001, "28456789", "Juan", "Pérez", new DateOnly(2020, 3, 12), "Producción", "Operario"),
                new ExcelEmpleadoRow(3, 1002, "30123456", "María", "Gómez", new DateOnly(2019, 6, 5), "Área Inexistente", "Operario"),
                // Analista existe en Administración, pero NO en Producción
                new ExcelEmpleadoRow(4, 1003, "32789456", "Carlos", "Fernández", new DateOnly(2021, 8, 18), "Producción", "Analista"),
                // DNI repetido de la fila 2
                new ExcelEmpleadoRow(5, 1004, "28456789", "Laura", "Rodríguez", new DateOnly(2021, 1, 1), "Producción", "Operario"),
                // Legajo repetido dentro del mismo archivo
                new ExcelEmpleadoRow(6, 1001, "33999888", "Pedro", "Ruiz", new DateOnly(2021, 1, 1), "Producción", "Operario")
            ],
            Asistencias:
            [
                new ExcelAsistenciaRow(2, 1001, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0)),
                new ExcelAsistenciaRow(3, 9999, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0)),
                new ExcelAsistenciaRow(4, 1001, new DateOnly(2026, 11, 3), new TimeOnly(17, 0), new TimeOnly(16, 30))
            ],
            ErroresLectura: ["Hoja Empleados, fila 7: formato de fecha inválido."]);

        var service = new ImportacionExcelService(uow, new StubExcelImportReader(data));
        var resultado = await service.ImportarAsync("Registros.xlsx", true, true);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(1, resultado.Value!.EmpleadosImportados);
        Assert.Equal(1, resultado.Value.AsistenciasImportadas);
        Assert.Equal(7, resultado.Value.Errores.Count);
        Assert.Contains(resultado.Value.Errores, e => e.Contains("fila 3", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(resultado.Value.Errores, e => e.Contains("fila 4", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(resultado.Value.Errores, e => e.Contains("fila 5", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(resultado.Value.Errores, e => e.Contains("fila 6", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(resultado.Value.Errores, e => e.Contains("fila 7", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2, resultado.Value.Errores.Count(e => e.Contains("Hoja Ingreso", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task Importar_NingunaOpcionMarcada_DevuelveFailure()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var reader = new StubExcelImportReader(new ExcelImportData([], [], []));
        var service = new ImportacionExcelService(uow, reader);

        var resultado = await service.ImportarAsync("Registros.xlsx", importarEmpleados: false, importarAsistencias: false);

        Assert.False(resultado.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
        Assert.Equal(0, reader.InvocationCount);
        Assert.Equal(0, uow.BeginTransactionCount);
    }

    [Fact]
    public async Task Importar_RutaVaciaOErrorFatalDeLectura_DevuelveFailureSinTransaccion()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var readerFatal = new StubExcelImportReader(new ExcelImportData([], [], ["El archivo especificado no existe."]));
        var service = new ImportacionExcelService(uow, readerFatal);

        var rutaVacia = await service.ImportarAsync("   ", true, true);
        var errorLectura = await service.ImportarAsync("inexistente.xlsx", true, false);

        Assert.False(rutaVacia.IsSuccess);
        Assert.False(errorLectura.IsSuccess);
        Assert.Contains("no existe", errorLectura.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, uow.BeginTransactionCount);
    }

    [Fact]
    public async Task Importar_ErrorAlGuardarAsistencias_EjecutaRollbackCompletoDeEmpleados()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        await SembrarEstructuraAsync(uow);
        uow.OnSavingAsistencias = () => throw new InvalidOperationException("Fallo simulado al persistir asistencias.");

        var data = new ExcelImportData(
            Empleados:
            [
                new ExcelEmpleadoRow(2, 1001, "28456789", "Juan", "Pérez", new DateOnly(2020, 3, 12), "Producción", "Operario")
            ],
            Asistencias:
            [
                new ExcelAsistenciaRow(2, 1001, new DateOnly(2026, 11, 2), new TimeOnly(8, 0), new TimeOnly(17, 0))
            ],
            ErroresLectura: []);

        var service = new ImportacionExcelService(uow, new StubExcelImportReader(data));
        var resultado = await service.ImportarAsync("Registros.xlsx", true, true);

        Assert.False(resultado.IsSuccess);
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);
        Assert.Empty(await uow.Empleados.GetAllWithDetailsAsync());
        Assert.Empty(await service.ListarAsistenciasAsync());
    }

    // --- Fakes en memoria ---

    private sealed class StubExcelImportReader(ExcelImportData data) : IExcelImportReader
    {
        public int InvocationCount { get; private set; }

        public ExcelImportData LeerArchivo(string rutaArchivo, bool leerEmpleados, bool leerAsistencias)
        {
            InvocationCount++;
            return data;
        }
    }

    private sealed class TransactionalInMemoryUnitOfWork : IUnitOfWork
    {
        private List<Area> _areas = new();
        private List<Rol> _roles = new();
        private List<Empleado> _empleados = new();
        private List<ConceptoSalarial> _conceptos = new();
        private List<Asistencia> _asistencias = new();
        private List<Feriado> _feriados = new();
        private List<Liquidacion> _liquidaciones = new();

        private readonly List<object> _pendingAdds = new();
        private Snapshot? _snapshot;

        public int BeginTransactionCount { get; private set; }
        public int CommitTransactionCount { get; private set; }
        public int RollbackTransactionCount { get; private set; }
        public int SaveChangesCount { get; private set; }
        public Action? OnSavingAsistencias { get; set; }

        public IAreaRepository Areas { get; }
        public IRolRepository Roles { get; }
        public IEmpleadoRepository Empleados { get; }
        public IConceptoSalarialRepository ConceptosSalariales { get; }
        public IAsistenciaRepository Asistencias { get; }
        public IFeriadoRepository Feriados { get; }
        public ILiquidacionRepository Liquidaciones { get; }

        public TransactionalInMemoryUnitOfWork()
        {
            Areas = new RepoArea(_areas, _roles, _empleados, _pendingAdds);
            Roles = new RepoRol(_roles, _empleados, _pendingAdds);
            Empleados = new RepoEmpleado(_empleados, _pendingAdds);
            ConceptosSalariales = new RepoConcepto(_conceptos, _pendingAdds);
            Asistencias = new RepoAsistencia(_asistencias, _pendingAdds);
            Feriados = new RepoFeriado(_feriados, _pendingAdds);
            Liquidaciones = new RepoLiquidacion(_liquidaciones, _pendingAdds);
        }

        public Task BeginTransactionAsync(CancellationToken ct = default)
        {
            BeginTransactionCount++;
            _snapshot = new Snapshot([.. _areas], [.. _roles], [.. _empleados], [.. _conceptos], [.. _asistencias], [.. _feriados], [.. _liquidaciones]);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveChangesCount++;
            if (_pendingAdds.OfType<Asistencia>().Any())
                OnSavingAsistencias?.Invoke();

            foreach (var item in _pendingAdds)
            {
                switch (item)
                {
                    case Area a: AssignId(_areas, a); _areas.Add(a); break;
                    case Rol r: AssignId(_roles, r); _roles.Add(r); break;
                    case Empleado e: AssignId(_empleados, e); _empleados.Add(e); break;
                    case ConceptoSalarial c: AssignId(_conceptos, c); _conceptos.Add(c); break;
                    case Asistencia asis: AssignId(_asistencias, asis); _asistencias.Add(asis); break;
                    case Feriado f: AssignId(_feriados, f); _feriados.Add(f); break;
                    case Liquidacion l: AssignId(_liquidaciones, l); _liquidaciones.Add(l); break;
                }
            }

            _pendingAdds.Clear();
            return Task.FromResult(1);
        }

        public Task CommitTransactionAsync(CancellationToken ct = default)
        {
            CommitTransactionCount++;
            _snapshot = null;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken ct = default)
        {
            RollbackTransactionCount++;
            _pendingAdds.Clear();
            if (_snapshot is not null)
            {
                Restore(_areas, _snapshot.Areas);
                Restore(_roles, _snapshot.Roles);
                Restore(_empleados, _snapshot.Empleados);
                Restore(_conceptos, _snapshot.Conceptos);
                Restore(_asistencias, _snapshot.Asistencias);
                Restore(_feriados, _snapshot.Feriados);
                Restore(_liquidaciones, _snapshot.Liquidaciones);
                _snapshot = null;
            }
            return Task.CompletedTask;
        }

        private static void Restore<T>(List<T> target, List<T> source) { target.Clear(); target.AddRange(source); }

        private static void AssignId<T>(List<T> existing, T entity) where T : class
        {
            var prop = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            if ((int)prop.GetValue(entity)! == 0)
            {
                int next = existing.Select(x => (int)prop.GetValue(x)!).DefaultIfEmpty(0).Max() + 1;
                prop.SetValue(entity, next);
            }
        }

        private sealed record Snapshot(
            List<Area> Areas,
            List<Rol> Roles,
            List<Empleado> Empleados,
            List<ConceptoSalarial> Conceptos,
            List<Asistencia> Asistencias,
            List<Feriado> Feriados,
            List<Liquidacion> Liquidaciones);
    }

    private sealed class RepoArea(List<Area> list, List<Rol> roles, List<Empleado> empleados, List<object> adds) : IAreaRepository
    {
        public Task<IReadOnlyList<Area>> GetAllAsync(bool soloActivas = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Area>>(list.Where(a => !soloActivas || a.Activo).ToList());
        public Task<Area?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(a => a.Id == id));
        public Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(list.Any(a => a.Id != excluirId && TextNormalizer.Normalize(a.Nombre) == TextNormalizer.Normalize(nombre)));
        public Task<bool> HasActiveRolesOrEmployeesAsync(int areaId, CancellationToken ct = default)
            => Task.FromResult(roles.Any(r => r.AreaId == areaId && r.Activo) || empleados.Any(e => e.AreaId == areaId && e.Activo));
        public Task AddAsync(Area area, CancellationToken ct = default) { adds.Add(area); return Task.CompletedTask; }
        public void Update(Area area) { }
    }

    private sealed class RepoRol(List<Rol> list, List<Empleado> empleados, List<object> adds) : IRolRepository
    {
        public Task<IReadOnlyList<Rol>> GetAllAsync(int? areaId = null, bool soloActivos = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Rol>>(list.Where(r => (!areaId.HasValue || r.AreaId == areaId.Value) && (!soloActivos || r.Activo)).ToList());
        public Task<Rol?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(r => r.Id == id));
        public Task<bool> ExistsByAreaAndNombreAsync(int areaId, string nombre, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(list.Any(r => r.AreaId == areaId && r.Id != excluirId && TextNormalizer.Normalize(r.Nombre) == TextNormalizer.Normalize(nombre)));
        public Task<bool> HasActiveEmployeesAsync(int rolId, CancellationToken ct = default)
            => Task.FromResult(empleados.Any(e => e.RolId == rolId && e.Activo));
        public Task<bool> HasAnyEmployeesAsync(int rolId, CancellationToken ct = default)
            => Task.FromResult(empleados.Any(e => e.RolId == rolId));
        public Task AddAsync(Rol rol, CancellationToken ct = default) { adds.Add(rol); return Task.CompletedTask; }
        public void Update(Rol rol) { }
    }

    private sealed class RepoEmpleado(List<Empleado> list, List<object> adds) : IEmpleadoRepository
    {
        public Task<IReadOnlyList<Empleado>> GetAllWithDetailsAsync(int? areaId = null, string? busqueda = null, bool soloActivos = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Empleado>>(list.Where(e => (!areaId.HasValue || e.AreaId == areaId.Value) && (!soloActivos || e.Activo)).ToList());
        public Task<Empleado?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(e => e.Id == id));
        public Task<IReadOnlyList<Empleado>> GetByIdsWithDetailsAsync(IEnumerable<int> ids, CancellationToken ct = default)
        {
            var set = ids.ToHashSet();
            return Task.FromResult<IReadOnlyList<Empleado>>(list.Where(e => set.Contains(e.Id)).ToList());
        }
        public Task<Empleado?> GetByLegajoAsync(int legajo, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(e => e.Legajo == legajo));
        public Task<bool> ExistsByLegajoAsync(int legajo, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(list.Any(e => e.Legajo == legajo && e.Id != excluirId));
        public Task<bool> ExistsByDniAsync(string dni, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(list.Any(e => e.Dni == dni && e.Id != excluirId));
        public Task AddAsync(Empleado empleado, CancellationToken ct = default) { adds.Add(empleado); return Task.CompletedTask; }
        public void Update(Empleado empleado) { }
    }

    private sealed class RepoConcepto(List<ConceptoSalarial> list, List<object> adds) : IConceptoSalarialRepository
    {
        public Task<IReadOnlyList<ConceptoSalarial>> GetAllAsync(bool soloActivos = false, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list);
        public Task<IReadOnlyList<ConceptoSalarial>> GetGlobalesActivosAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list.Where(c => c.Activo && c.EsGlobal).ToList());
        public Task<IReadOnlyList<ConceptoSalarial>> GetNoGlobalesActivosAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list.Where(c => c.Activo && !c.EsGlobal).ToList());
        public Task<ConceptoSalarial?> GetByIdAsync(int id, CancellationToken ct = default) => Task.FromResult(list.FirstOrDefault(c => c.Id == id));
        public Task<IReadOnlyList<ConceptoSalarial>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list);
        public Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default) => Task.FromResult(false);
        public Task AddAsync(ConceptoSalarial concepto, CancellationToken ct = default) { adds.Add(concepto); return Task.CompletedTask; }
        public void Update(ConceptoSalarial concepto) { }
    }

    private sealed class RepoAsistencia(List<Asistencia> list, List<object> adds) : IAsistenciaRepository
    {
        public Task<IReadOnlyList<Asistencia>> GetByPeriodoAsync(int? anio = null, int? mes = null, int? empleadoId = null, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Asistencia>>(list.Where(a =>
                (!anio.HasValue || a.Fecha.Year == anio.Value) &&
                (!mes.HasValue || a.Fecha.Month == mes.Value) &&
                (!empleadoId.HasValue || a.EmpleadoId == empleadoId.Value)).ToList());

        public Task<IReadOnlyList<Asistencia>> GetByEmpleadosYPeriodoAsync(IEnumerable<int> empleadoIds, int anio, int mes, CancellationToken ct = default)
        {
            var set = empleadoIds.ToHashSet();
            return Task.FromResult<IReadOnlyList<Asistencia>>(list.Where(a =>
                set.Contains(a.EmpleadoId) && a.Fecha.Year == anio && a.Fecha.Month == mes).ToList());
        }

        public Task<bool> ExistsAsync(int empleadoId, DateOnly fecha, CancellationToken ct = default)
            => Task.FromResult(list.Any(a => a.EmpleadoId == empleadoId && a.Fecha == fecha));

        public Task AddAsync(Asistencia asistencia, CancellationToken ct = default) { adds.Add(asistencia); return Task.CompletedTask; }
        public Task AddRangeAsync(IEnumerable<Asistencia> asistencias, CancellationToken ct = default) { adds.AddRange(asistencias); return Task.CompletedTask; }
    }

    private sealed class RepoFeriado(List<Feriado> list, List<object> adds) : IFeriadoRepository
    {
        public Task<IReadOnlyList<Feriado>> GetAllAsync(int? anio = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Feriado>>(list);
        public Task<Feriado?> GetByIdAsync(int id, CancellationToken ct = default) => Task.FromResult(list.FirstOrDefault(f => f.Id == id));
        public Task<bool> ExistsByFechaAsync(DateOnly fecha, CancellationToken ct = default) => Task.FromResult(false);
        public Task AddAsync(Feriado feriado, CancellationToken ct = default) { adds.Add(feriado); return Task.CompletedTask; }
        public void Delete(Feriado feriado) { }
    }

    private sealed class RepoLiquidacion(List<Liquidacion> list, List<object> adds) : ILiquidacionRepository
    {
        public Task<IReadOnlyList<Liquidacion>> GetAllAsync(int? anio = null, int? mes = null, int? empleadoId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Liquidacion>>(list);
        public Task<Liquidacion?> GetByIdWithDetallesAsync(int id, CancellationToken ct = default) => Task.FromResult(list.FirstOrDefault(l => l.Id == id));
        public Task<IReadOnlyList<int>> GetEmpleadoIdsLiquidadosEnPeriodoAsync(int anio, int mes, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<int>>(Array.Empty<int>());
        public Task<bool> ExistsAsync(int empleadoId, int anio, int mes, CancellationToken ct = default) => Task.FromResult(false);
        public Task AddAsync(Liquidacion liquidacion, CancellationToken ct = default) { adds.Add(liquidacion); return Task.CompletedTask; }
        public Task AddRangeAsync(IEnumerable<Liquidacion> liquidaciones, CancellationToken ct = default) { adds.AddRange(liquidaciones); return Task.CompletedTask; }
        public void Delete(Liquidacion liquidacion) { }
    }
}
