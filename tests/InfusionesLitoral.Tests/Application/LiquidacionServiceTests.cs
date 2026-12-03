using System.Reflection;
using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.Domain.Services;

namespace InfusionesLitoral.Tests.Application;

public class LiquidacionServiceTests
{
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

    private static async Task<(Area Area, Rol RolOperario, Rol RolSupervisora, Empleado Emp1, Empleado Emp2)>
        SembrarEscenarioBaseAsync(TransactionalInMemoryUnitOfWork uow)
    {
        var area = new Area("Producción");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rolOperario = new Rol("Operario", area, 900_000m);
        var rolSupervisora = new Rol("Supervisora", area, 1_350_000m);
        await uow.Roles.AddAsync(rolOperario);
        await uow.Roles.AddAsync(rolSupervisora);
        await uow.SaveChangesAsync();

        var emp1 = new Empleado(1001, "28456789", "Juan", "Pérez", new DateOnly(2020, 3, 1), area, rolOperario);
        var emp2 = new Empleado(1002, "30123456", "María", "Gómez", new DateOnly(2019, 6, 5), area, rolSupervisora);
        await uow.Empleados.AddAsync(emp1);
        await uow.Empleados.AddAsync(emp2);

        var presentismo = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 8.33m, esGlobal: true);
        var jubilacion = new ConceptoSalarial("Jubilación", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 11m, esGlobal: true);
        var viaticos = new ConceptoSalarial("Viáticos", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 50_000m, esGlobal: false);
        await uow.ConceptosSalariales.AddAsync(presentismo);
        await uow.ConceptosSalariales.AddAsync(jubilacion);
        await uow.ConceptosSalariales.AddAsync(viaticos);
        await uow.SaveChangesAsync();

        emp1.AgregarConcepto(viaticos);

        return (area, rolOperario, rolSupervisora, emp1, emp2);
    }

    [Fact]
    public async Task ProcesarLiquidacion_LoteValido_IniciaYConfirmaTransaccion_YGuardaLiquidaciones()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (_, _, _, emp1, emp2) = await SembrarEscenarioBaseAsync(uow);

        // Feriado en día hábil dentro del período y asistencias dentro y fuera de noviembre 2026
        await uow.Feriados.AddAsync(new Feriado(new DateOnly(2026, 11, 20), "Soberanía Nacional"));
        await uow.Asistencias.AddRangeAsync(
        [
            // Emp1: 1 demora ($3.000) + 5 hs 100% sábado ($45.000)
            new Asistencia(emp1.Id, new DateOnly(2026, 11, 3), new TimeOnly(8, 20), new TimeOnly(17, 0)),
            new Asistencia(emp1.Id, new DateOnly(2026, 11, 7), new TimeOnly(8, 0), new TimeOnly(13, 0)),
            // Asistencia de octubre (no debe afectar ni contar en noviembre)
            new Asistencia(emp1.Id, new DateOnly(2026, 10, 30), new TimeOnly(8, 30), new TimeOnly(19, 0)),
            // Emp2: 08:10 no descuenta demora, 1h extra 50% ($10.125)
            new Asistencia(emp2.Id, new DateOnly(2026, 11, 2), new TimeOnly(8, 10), new TimeOnly(17, 0)),
            new Asistencia(emp2.Id, new DateOnly(2026, 11, 3), new TimeOnly(8, 0), new TimeOnly(18, 0))
        ]);
        await uow.SaveChangesAsync();

        var service = new LiquidacionService(uow, CrearMotor());
        var estadoPrevio = await service.ObtenerEstadoPeriodoAsync(2026, 11);

        Assert.Equal(2, estadoPrevio.Count);
        Assert.All(estadoPrevio, e => Assert.False(e.YaLiquidado));
        Assert.Equal(2, estadoPrevio.Single(e => e.EmpleadoId == emp1.Id).CantidadAsistencias);
        Assert.Equal(2, estadoPrevio.Single(e => e.EmpleadoId == emp2.Id).CantidadAsistencias);

        var resultado = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id, emp2.Id]));

        Assert.True(resultado.IsSuccess);
        Assert.NotNull(resultado.Value);
        Assert.Equal(2, resultado.Value!.CantidadLiquidadas);
        Assert.Equal(2, resultado.Value.Liquidaciones.Count);
        Assert.Empty(resultado.Value.Advertencias);

        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(1, uow.CommitTransactionCount);
        Assert.Equal(0, uow.RollbackTransactionCount);

        var resumenEmp1 = Assert.Single(resultado.Value.Liquidaciones, l => l.EmpleadoId == emp1.Id);
        // SueldoBase 900.000 + Presentismo 74.970 + Viáticos 50.000 = 124.970 adicionales; Jubilación 99.000; 5h100% = 45.000; demora = 3.000
        Assert.Equal(900_000m, resumenEmp1.SueldoBase);
        Assert.Equal(124_970m, resumenEmp1.TotalAdicionales);
        Assert.Equal(45_000m, resumenEmp1.TotalHorasExtras);
        Assert.Equal(99_000m, resumenEmp1.TotalDeducciones);
        Assert.Equal(3_000m, resumenEmp1.TotalDescuentosDemoras);
        Assert.Equal(967_970m, resumenEmp1.SueldoNeto);

        var resumenEmp2 = Assert.Single(resultado.Value.Liquidaciones, l => l.EmpleadoId == emp2.Id);
        // SueldoBase 1.350.000 + Presentismo 112.455; Jubilación 148.500; 1h50% = 10.125; demora = 0
        Assert.Equal(1_350_000m, resumenEmp2.SueldoBase);
        Assert.Equal(112_455m, resumenEmp2.TotalAdicionales);
        Assert.Equal(10_125m, resumenEmp2.TotalHorasExtras);
        Assert.Equal(148_500m, resumenEmp2.TotalDeducciones);
        Assert.Equal(0m, resumenEmp2.TotalDescuentosDemoras);
        Assert.Equal(1_324_080m, resumenEmp2.SueldoNeto);

        var estadoPosterior = await service.ObtenerEstadoPeriodoAsync(2026, 11);
        Assert.All(estadoPosterior, e => Assert.True(e.YaLiquidado));

        var listado = await service.ListarLiquidacionesAsync(2026, 11);
        Assert.Equal(2, listado.Count);

        var listadoEmp1 = await service.ListarLiquidacionesAsync(2026, 11, emp1.Id);
        var unicoEmp1 = Assert.Single(listadoEmp1);
        Assert.Equal(emp1.Id, unicoEmp1.EmpleadoId);

        var detalle = await service.ObtenerDetalleAsync(resumenEmp1.Id);
        Assert.True(detalle.IsSuccess);
        Assert.Equal("28456789", detalle.Value!.Dni);
        Assert.Equal(1001, detalle.Value.Legajo);
        Assert.NotEmpty(detalle.Value.Detalles);
    }

    [Fact]
    public async Task ProcesarLiquidacion_EmpleadoYaLiquidadoEnPeriodo_DevuelveFailureSinGuardarNada()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (_, _, _, emp1, emp2) = await SembrarEscenarioBaseAsync(uow);
        var service = new LiquidacionService(uow, CrearMotor());

        var primera = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id]));
        Assert.True(primera.IsSuccess);

        var segunda = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id, emp2.Id]));

        Assert.False(segunda.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(segunda.Error));
        Assert.Equal(1, uow.CommitTransactionCount); // Solo el de la primera ejecución
        var liquidaciones = await service.ListarLiquidacionesAsync(2026, 11);
        Assert.Single(liquidaciones);
        Assert.Equal(emp1.Id, liquidaciones[0].EmpleadoId);
    }

    [Fact]
    public async Task ReviewFocus_ProcesarLiquidacion_ErrorAlGuardarSegundoEmpleado_EjecutaRollbackCompleto()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (_, _, _, emp1, emp2) = await SembrarEscenarioBaseAsync(uow);

        // Simula que el primer registro se inserta dentro de la transacción y falla al persistir el segundo
        uow.OnSavingLiquidacion = (_, indexInSave) =>
        {
            if (indexInSave == 2)
                throw new InvalidOperationException("Fallo simulado de SQL Server al guardar el segundo empleado.");
        };

        var service = new LiquidacionService(uow, CrearMotor());
        var resultado = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id, emp2.Id]));

        Assert.False(resultado.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error));
        Assert.Equal(1, uow.BeginTransactionCount);
        Assert.Equal(0, uow.CommitTransactionCount);
        Assert.Equal(1, uow.RollbackTransactionCount);

        // La primera liquidación parcialmente insertada debe haberse revertido por completo
        var persistidas = await service.ListarLiquidacionesAsync(2026, 11);
        Assert.Empty(persistidas);

        var estado = await service.ObtenerEstadoPeriodoAsync(2026, 11);
        Assert.All(estado, e => Assert.False(e.YaLiquidado));
    }

    [Fact]
    public async Task ProcesarLiquidacion_SinAsistenciasEnPeriodo_LiquidaYAgregaAdvertenciaEnResultado()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (_, _, _, emp1, _) = await SembrarEscenarioBaseAsync(uow);

        // Solo hay asistencia en octubre, no en noviembre
        await uow.Asistencias.AddAsync(new Asistencia(emp1.Id, new DateOnly(2026, 10, 15), new TimeOnly(8, 30), new TimeOnly(19, 0)));
        await uow.SaveChangesAsync();

        var service = new LiquidacionService(uow, CrearMotor());
        var resultado = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id]));

        Assert.True(resultado.IsSuccess);
        Assert.Equal(1, resultado.Value!.CantidadLiquidadas);
        var liq = Assert.Single(resultado.Value.Liquidaciones);
        Assert.Equal(0m, liq.TotalHorasExtras);
        Assert.Equal(0m, liq.TotalDescuentosDemoras);
        Assert.Equal(900_000m + 124_970m - 99_000m, liq.SueldoNeto);
        Assert.NotEmpty(resultado.Value.Advertencias);
    }

    [Fact]
    public async Task AnularLiquidacion_Existente_EliminaYPermiteReliquidar()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (_, _, _, emp1, _) = await SembrarEscenarioBaseAsync(uow);
        var service = new LiquidacionService(uow, CrearMotor());

        var primera = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id]));
        Assert.True(primera.IsSuccess);
        int liquidacionId = primera.Value!.Liquidaciones[0].Id;

        var anular = await service.AnularLiquidacionAsync(liquidacionId);
        Assert.True(anular.IsSuccess);
        Assert.Empty(await service.ListarLiquidacionesAsync(2026, 11));
        Assert.False((await service.ObtenerDetalleAsync(liquidacionId)).IsSuccess);

        var estado = await service.ObtenerEstadoPeriodoAsync(2026, 11);
        Assert.False(estado.Single(e => e.EmpleadoId == emp1.Id).YaLiquidado);

        var reliquidacion = await service.ProcesarLiquidacionAsync(
            new ProcesarLiquidacionRequestDto(2026, 11, [emp1.Id]));
        Assert.True(reliquidacion.IsSuccess);
        Assert.Single(await service.ListarLiquidacionesAsync(2026, 11));
    }

    [Fact]
    public async Task ProcesarLiquidacion_ValidacionesDeEntradaYEstado_DevuelveFailureSinTransaccion()
    {
        var uow = new TransactionalInMemoryUnitOfWork();
        var (_, _, _, emp1, emp2) = await SembrarEscenarioBaseAsync(uow);
        emp2.Desactivar();
        await uow.SaveChangesAsync();

        var service = new LiquidacionService(uow, CrearMotor());

        var anioInvalido = await service.ProcesarLiquidacionAsync(new ProcesarLiquidacionRequestDto(1999, 11, [emp1.Id]));
        var mesInvalido = await service.ProcesarLiquidacionAsync(new ProcesarLiquidacionRequestDto(2026, 13, [emp1.Id]));
        var sinEmpleados = await service.ProcesarLiquidacionAsync(new ProcesarLiquidacionRequestDto(2026, 11, Array.Empty<int>()));
        var inexistente = await service.ProcesarLiquidacionAsync(new ProcesarLiquidacionRequestDto(2026, 11, [9999]));
        var inactivo = await service.ProcesarLiquidacionAsync(new ProcesarLiquidacionRequestDto(2026, 11, [emp2.Id]));
        var anularInexistente = await service.AnularLiquidacionAsync(9999);

        Assert.False(anioInvalido.IsSuccess);
        Assert.False(mesInvalido.IsSuccess);
        Assert.False(sinEmpleados.IsSuccess);
        Assert.False(inexistente.IsSuccess);
        Assert.False(inactivo.IsSuccess);
        Assert.False(anularInexistente.IsSuccess);
        Assert.Equal(0, uow.BeginTransactionCount);
    }

    // --- Test double transaccional en memoria con filtrado real y rollback atómico ---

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
        private readonly List<object> _pendingDeletes = new();
        private Snapshot? _snapshot;

        public int BeginTransactionCount { get; private set; }
        public int CommitTransactionCount { get; private set; }
        public int RollbackTransactionCount { get; private set; }
        public Action<Liquidacion, int>? OnSavingLiquidacion { get; set; }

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
            Feriados = new RepoFeriado(_feriados, _pendingAdds, _pendingDeletes);
            Liquidaciones = new RepoLiquidacion(_liquidaciones, _pendingAdds, _pendingDeletes);
        }

        public Task BeginTransactionAsync(CancellationToken ct = default)
        {
            BeginTransactionCount++;
            _snapshot = new Snapshot(
                [.. _areas],
                [.. _roles],
                [.. _empleados],
                [.. _conceptos],
                [.. _asistencias],
                [.. _feriados],
                [.. _liquidaciones]);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            int liquidacionSaveIndex = 0;

            foreach (var item in _pendingDeletes)
            {
                switch (item)
                {
                    case Feriado f:
                        _feriados.Remove(f);
                        break;
                    case Liquidacion l:
                        _liquidaciones.Remove(l);
                        break;
                }
            }

            foreach (var item in _pendingAdds)
            {
                switch (item)
                {
                    case Area a:
                        AssignId(_areas, a);
                        _areas.Add(a);
                        break;
                    case Rol r:
                        AssignId(_roles, r);
                        _roles.Add(r);
                        break;
                    case Empleado e:
                        AssignId(_empleados, e);
                        _empleados.Add(e);
                        break;
                    case ConceptoSalarial c:
                        AssignId(_conceptos, c);
                        _conceptos.Add(c);
                        break;
                    case Asistencia asis:
                        AssignId(_asistencias, asis);
                        _asistencias.Add(asis);
                        break;
                    case Feriado f:
                        AssignId(_feriados, f);
                        _feriados.Add(f);
                        break;
                    case Liquidacion liq:
                        liquidacionSaveIndex++;
                        OnSavingLiquidacion?.Invoke(liq, liquidacionSaveIndex);
                        AssignId(_liquidaciones, liq);
                        AssignDetalleIds(liq);
                        _liquidaciones.Add(liq);
                        break;
                }
            }

            _pendingDeletes.Clear();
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
            _pendingDeletes.Clear();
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

        private static void Restore<T>(List<T> target, List<T> source)
        {
            target.Clear();
            target.AddRange(source);
        }

        private static void AssignId<T>(List<T> existing, T entity) where T : class
        {
            var prop = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            if ((int)prop.GetValue(entity)! == 0)
            {
                int next = existing.Select(x => (int)prop.GetValue(x)!).DefaultIfEmpty(0).Max() + 1;
                prop.SetValue(entity, next);
            }
        }

        private void AssignDetalleIds(Liquidacion liq)
        {
            var prop = typeof(LiquidacionDetalle).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            int next = _liquidaciones.SelectMany(l => l.Detalles).Select(d => d.Id).DefaultIfEmpty(0).Max() + 1;
            foreach (var detalle in liq.Detalles)
            {
                if (detalle.Id == 0)
                    prop.SetValue(detalle, next++);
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
        public Task<IReadOnlyList<ConceptoSalarial>> GetAllAsync(bool soloActivos = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list.Where(c => !soloActivos || c.Activo).ToList());
        public Task<IReadOnlyList<ConceptoSalarial>> GetGlobalesActivosAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list.Where(c => c.Activo && c.EsGlobal).ToList());
        public Task<IReadOnlyList<ConceptoSalarial>> GetNoGlobalesActivosAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list.Where(c => c.Activo && !c.EsGlobal).ToList());
        public Task<ConceptoSalarial?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(c => c.Id == id));
        public Task<IReadOnlyList<ConceptoSalarial>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
        {
            var set = ids.ToHashSet();
            return Task.FromResult<IReadOnlyList<ConceptoSalarial>>(list.Where(c => set.Contains(c.Id)).ToList());
        }
        public Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(list.Any(c => c.Id != excluirId && TextNormalizer.Normalize(c.Nombre) == TextNormalizer.Normalize(nombre)));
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

    private sealed class RepoFeriado(List<Feriado> list, List<object> adds, List<object> deletes) : IFeriadoRepository
    {
        public Task<IReadOnlyList<Feriado>> GetAllAsync(int? anio = null, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Feriado>>(list.Where(f => !anio.HasValue || f.Fecha.Year == anio.Value).ToList());
        public Task<Feriado?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(f => f.Id == id));
        public Task<bool> ExistsByFechaAsync(DateOnly fecha, CancellationToken ct = default)
            => Task.FromResult(list.Any(f => f.Fecha == fecha));
        public Task AddAsync(Feriado feriado, CancellationToken ct = default) { adds.Add(feriado); return Task.CompletedTask; }
        public void Delete(Feriado feriado) => deletes.Add(feriado);
    }

    private sealed class RepoLiquidacion(List<Liquidacion> list, List<object> adds, List<object> deletes) : ILiquidacionRepository
    {
        public Task<IReadOnlyList<Liquidacion>> GetAllAsync(int? anio = null, int? mes = null, int? empleadoId = null, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Liquidacion>>(list.Where(l =>
                (!anio.HasValue || l.Anio == anio.Value) &&
                (!mes.HasValue || l.Mes == mes.Value) &&
                (!empleadoId.HasValue || l.EmpleadoId == empleadoId.Value)).ToList());

        public Task<Liquidacion?> GetByIdWithDetallesAsync(int id, CancellationToken ct = default)
            => Task.FromResult(list.FirstOrDefault(l => l.Id == id));

        public Task<IReadOnlyList<int>> GetEmpleadoIdsLiquidadosEnPeriodoAsync(int anio, int mes, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<int>>(list.Where(l => l.Anio == anio && l.Mes == mes).Select(l => l.EmpleadoId).ToList());

        public Task<bool> ExistsAsync(int empleadoId, int anio, int mes, CancellationToken ct = default)
            => Task.FromResult(list.Any(l => l.EmpleadoId == empleadoId && l.Anio == anio && l.Mes == mes));

        public Task AddAsync(Liquidacion liquidacion, CancellationToken ct = default) { adds.Add(liquidacion); return Task.CompletedTask; }
        public Task AddRangeAsync(IEnumerable<Liquidacion> liquidaciones, CancellationToken ct = default) { adds.AddRange(liquidaciones); return Task.CompletedTask; }
        public void Delete(Liquidacion liquidacion) => deletes.Add(liquidacion);
    }
}
