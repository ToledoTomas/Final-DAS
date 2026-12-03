using System.Reflection;
using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;

namespace InfusionesLitoral.Tests.Application;

public class AdministracionServicesTests
{
    private static void SetId<T>(T entity, int id) where T : class
    {
        var prop = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prop!.SetValue(entity, id);
    }

    [Fact]
    public async Task AreaService_NombreDuplicadoCaseInsensitive_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var service = new AreaService(uow);

        var primera = await service.CrearAsync(new CrearAreaDto("Producción"));
        var duplicada = await service.CrearAsync(new CrearAreaDto("  produccion  "));

        Assert.True(primera.IsSuccess);
        Assert.False(duplicada.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(duplicada.Error));
    }

    [Fact]
    public async Task ReviewFocus_AreaService_DesactivarConRolesActivosOEmpleadosActivos_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var area = new Area("Logística");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rol = new Rol("Chofer", area, 950_000m);
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        var areaService = new AreaService(uow);
        var resConRolActivo = await areaService.CambiarEstadoAsync(area.Id, false);

        Assert.False(resConRolActivo.IsSuccess);
        Assert.True(area.Activo);

        // Desactivar el rol permite desactivar el área si no tiene empleados activos
        rol.Desactivar();
        var resSinActivos = await areaService.CambiarEstadoAsync(area.Id, false);
        Assert.True(resSinActivos.IsSuccess);
        Assert.False(area.Activo);

        // Si el área tiene un empleado activo (aunque el rol esté inactivo), rechaza desactivar
        area.Activar();
        var empleado = new Empleado(1001, "30111222", "Juan", "Pérez", new DateOnly(2024, 1, 10), area, rol);
        await uow.Empleados.AddAsync(empleado);
        await uow.SaveChangesAsync();

        var resConEmpleadoActivo = await areaService.CambiarEstadoAsync(area.Id, false);
        Assert.False(resConEmpleadoActivo.IsSuccess);
        Assert.True(area.Activo);
    }

    [Fact]
    public async Task RolService_MismoNombreEnDistintaArea_PermiteCrear_YMismoNombreEnMismaArea_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var areaProd = new Area("Producción");
        var areaLog = new Area("Logística");
        await uow.Areas.AddAsync(areaProd);
        await uow.Areas.AddAsync(areaLog);
        await uow.SaveChangesAsync();

        var service = new RolService(uow);

        var r1 = await service.CrearAsync(new CrearRolDto("Supervisora", areaProd.Id, 1_350_000m));
        var r2 = await service.CrearAsync(new CrearRolDto("Supervisora", areaLog.Id, 1_300_000m));
        var rDuplicado = await service.CrearAsync(new CrearRolDto("  SUPERVISORA ", areaProd.Id, 1_400_000m));

        Assert.True(r1.IsSuccess);
        Assert.True(r2.IsSuccess);
        Assert.False(rDuplicado.IsSuccess);
    }

    [Fact]
    public async Task ReviewFocus_RolService_DesactivarOCambiarAreaConEmpleadosActivos_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var area1 = new Area("Producción");
        var area2 = new Area("Control de calidad");
        await uow.Areas.AddAsync(area1);
        await uow.Areas.AddAsync(area2);
        await uow.SaveChangesAsync();

        var rol = new Rol("Operario", area1, 900_000m);
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        var empleado = new Empleado(1002, "31222333", "Ana", "Gómez", new DateOnly(2024, 2, 1), area1, rol);
        await uow.Empleados.AddAsync(empleado);
        await uow.SaveChangesAsync();

        var service = new RolService(uow);

        var resDesactivar = await service.CambiarEstadoAsync(rol.Id, false);
        var resCambiarArea = await service.ActualizarAsync(new ActualizarRolDto(rol.Id, "Operario", area2.Id, 950_000m));

        Assert.False(resDesactivar.IsSuccess);
        Assert.True(rol.Activo);
        Assert.False(resCambiarArea.IsSuccess);
        Assert.Equal(area1.Id, rol.AreaId);
    }

    [Fact]
    public async Task EmpleadoService_CrearConRolDeOtraArea_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var areaProd = new Area("Producción");
        var areaAdmin = new Area("Administración");
        await uow.Areas.AddAsync(areaProd);
        await uow.Areas.AddAsync(areaAdmin);
        await uow.SaveChangesAsync();

        var rolAnalista = new Rol("Analista", areaAdmin, 1_150_000m);
        await uow.Roles.AddAsync(rolAnalista);
        await uow.SaveChangesAsync();

        var service = new EmpleadoService(uow);
        var res = await service.CrearAsync(new CrearEmpleadoDto(
            Legajo: 1003,
            Dni: "32333444",
            Nombre: "Carlos",
            Apellido: "López",
            FechaIngreso: new DateOnly(2024, 5, 1),
            AreaId: areaProd.Id,
            RolId: rolAnalista.Id));

        Assert.False(res.IsSuccess);
        Assert.Empty(await service.ListarAsync());
    }

    [Fact]
    public async Task EmpleadoService_LegajoODniDuplicado_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var area = new Area("Mantenimiento");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rol = new Rol("Técnico", area, 1_100_000m);
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        var service = new EmpleadoService(uow);
        var ok = await service.CrearAsync(new CrearEmpleadoDto(
            1004, "33444555", "Laura", "Díaz", new DateOnly(2023, 6, 1), area.Id, rol.Id));

        var legajoDuplicado = await service.CrearAsync(new CrearEmpleadoDto(
            1004, "34555666", "Pedro", "Ruiz", new DateOnly(2023, 7, 1), area.Id, rol.Id));

        var dniDuplicado = await service.CrearAsync(new CrearEmpleadoDto(
            1005, "33444555", "Pedro", "Ruiz", new DateOnly(2023, 7, 1), area.Id, rol.Id));

        Assert.True(ok.IsSuccess);
        Assert.False(legajoDuplicado.IsSuccess);
        Assert.False(dniDuplicado.IsSuccess);
    }

    [Fact]
    public async Task EmpleadoService_SueldoBaseEnDtoProvieneAutomaticamenteDelRol()
    {
        var uow = new InMemoryUnitOfWork();
        var area = new Area("Producción");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rol = new Rol("Supervisora", area, 1_350_000m);
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        var service = new EmpleadoService(uow);
        var creado = await service.CrearAsync(new CrearEmpleadoDto(
            1006, "35666777", "Marta", "Sosa", new DateOnly(2022, 4, 15), area.Id, rol.Id));

        Assert.True(creado.IsSuccess);
        Assert.Equal(1_350_000m, creado.Value!.SueldoBase);

        var detalle = await service.ObtenerPorIdAsync(creado.Value.Id);
        Assert.True(detalle.IsSuccess);
        Assert.Equal(1_350_000m, detalle.Value!.SueldoBase);
    }

    [Fact]
    public async Task EmpleadoService_AsignarConceptos_SoloPermiteConceptosNoGlobalesActivos()
    {
        var uow = new InMemoryUnitOfWork();
        var area = new Area("Logística");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rol = new Rol("Operario", area, 880_000m);
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        var empleado = new Empleado(1007, "36777888", "Diego", "Vera", new DateOnly(2024, 3, 1), area, rol);
        await uow.Empleados.AddAsync(empleado);

        var noGlobalActivo = new ConceptoSalarial("Viáticos", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 50_000m, esGlobal: false);
        var globalActivo = new ConceptoSalarial("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 8.33m, esGlobal: true);
        var noGlobalInactivo = new ConceptoSalarial("Bono viejo", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 10_000m, esGlobal: false);
        noGlobalInactivo.Desactivar();

        await uow.ConceptosSalariales.AddAsync(noGlobalActivo);
        await uow.ConceptosSalariales.AddAsync(globalActivo);
        await uow.ConceptosSalariales.AddAsync(noGlobalInactivo);
        await uow.SaveChangesAsync();

        var service = new EmpleadoService(uow);

        var conGlobal = await service.AsignarConceptosAsync(empleado.Id, new[] { globalActivo.Id });
        var conInactivo = await service.AsignarConceptosAsync(empleado.Id, new[] { noGlobalInactivo.Id });
        var conInexistente = await service.AsignarConceptosAsync(empleado.Id, new[] { 9999 });
        var valido = await service.AsignarConceptosAsync(empleado.Id, new[] { noGlobalActivo.Id });

        Assert.False(conGlobal.IsSuccess);
        Assert.False(conInactivo.IsSuccess);
        Assert.False(conInexistente.IsSuccess);
        Assert.True(valido.IsSuccess);
        Assert.Single(empleado.ConceptosAsignados);
    }

    [Fact]
    public async Task ConceptoService_NombreDuplicadoOPorcentajeFueraDeRango_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var service = new ConceptoSalarialService(uow);

        var ok = await service.CrearAsync(new CrearConceptoDto("Jubilación", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 11m, true));
        var duplicado = await service.CrearAsync(new CrearConceptoDto("jubilacion", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 11m, true));
        var porcentajeMayor100 = await service.CrearAsync(new CrearConceptoDto("Extra", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 120m, false));
        var valorCero = await service.CrearAsync(new CrearConceptoDto("Cero", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 0m, false));

        Assert.True(ok.IsSuccess);
        Assert.False(duplicado.IsSuccess);
        Assert.False(porcentajeMayor100.IsSuccess);
        Assert.False(valorCero.IsSuccess);
    }

    [Fact]
    public async Task FeriadoService_FechaDuplicada_DevuelveFailure()
    {
        var uow = new InMemoryUnitOfWork();
        var service = new FeriadoService(uow);

        var ok = await service.CrearAsync(new CrearFeriadoDto(new DateOnly(2026, 11, 20), "Día de la Soberanía Nacional"));
        var duplicado = await service.CrearAsync(new CrearFeriadoDto(new DateOnly(2026, 11, 20), "Otro nombre"));

        Assert.True(ok.IsSuccess);
        Assert.False(duplicado.IsSuccess);
    }

    [Fact]
    public async Task RolService_ReactivarConAreaInactiva_DevuelveFailure_YConAreaActiva_PermiteReactivar()
    {
        var uow = new InMemoryUnitOfWork();
        var area = new Area("Producción");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rol = new Rol("Operario", area, 900_000m);
        rol.Desactivar();
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        area.Desactivar();

        var service = new RolService(uow);
        var conAreaInactiva = await service.CambiarEstadoAsync(rol.Id, true);

        Assert.False(conAreaInactiva.IsSuccess);
        Assert.False(rol.Activo);

        area.Activar();
        var conAreaActiva = await service.CambiarEstadoAsync(rol.Id, true);

        Assert.True(conAreaActiva.IsSuccess);
        Assert.True(rol.Activo);
    }

    [Fact]
    public async Task EmpleadoService_ReactivarConAreaORolInactivos_DevuelveFailure_YConAmbosActivos_PermiteReactivar()
    {
        var uow = new InMemoryUnitOfWork();
        var area = new Area("Logística");
        await uow.Areas.AddAsync(area);
        await uow.SaveChangesAsync();

        var rol = new Rol("Operario", area, 880_000m);
        await uow.Roles.AddAsync(rol);
        await uow.SaveChangesAsync();

        var empleado = new Empleado(1008, "37888999", "Sofía", "Méndez", new DateOnly(2024, 4, 1), area, rol);
        empleado.Desactivar();
        await uow.Empleados.AddAsync(empleado);
        await uow.SaveChangesAsync();

        var service = new EmpleadoService(uow);

        // Con rol inactivo (área activa) -> falla
        rol.Desactivar();
        var conRolInactivo = await service.CambiarEstadoAsync(empleado.Id, true);
        Assert.False(conRolInactivo.IsSuccess);
        Assert.False(empleado.Activo);

        // Con área inactiva (rol activo) -> falla
        rol.Activar();
        area.Desactivar();
        var conAreaInactiva = await service.CambiarEstadoAsync(empleado.Id, true);
        Assert.False(conAreaInactiva.IsSuccess);
        Assert.False(empleado.Activo);

        // Con ambos activos -> permite reactivar
        area.Activar();
        var conAmbosActivos = await service.CambiarEstadoAsync(empleado.Id, true);
        Assert.True(conAmbosActivos.IsSuccess);
        Assert.True(empleado.Activo);
    }

    // --- Fakes livianos en memoria para tests de Application ---

    private sealed class InMemoryUnitOfWork : IUnitOfWork
    {
        private readonly List<Area> _areas = new();
        private readonly List<Rol> _roles = new();
        private readonly List<Empleado> _empleados = new();
        private readonly List<ConceptoSalarial> _conceptos = new();
        private readonly List<Asistencia> _asistencias = new();
        private readonly List<Feriado> _feriados = new();
        private readonly List<Liquidacion> _liquidaciones = new();

        public IAreaRepository Areas { get; }
        public IRolRepository Roles { get; }
        public IEmpleadoRepository Empleados { get; }
        public IConceptoSalarialRepository ConceptosSalariales { get; }
        public IAsistenciaRepository Asistencias { get; }
        public IFeriadoRepository Feriados { get; }
        public ILiquidacionRepository Liquidaciones { get; }

        public InMemoryUnitOfWork()
        {
            Areas = new InMemoryAreaRepository(_areas, _roles, _empleados);
            Roles = new InMemoryRolRepository(_roles, _empleados);
            Empleados = new InMemoryEmpleadoRepository(_empleados);
            ConceptosSalariales = new InMemoryConceptoSalarialRepository(_conceptos);
            Asistencias = new InMemoryAsistenciaRepository(_asistencias);
            Feriados = new InMemoryFeriadoRepository(_feriados);
            Liquidaciones = new InMemoryLiquidacionRepository(_liquidaciones);
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            AssignIds(_areas);
            AssignIds(_roles);
            AssignIds(_empleados);
            AssignIds(_conceptos);
            AssignIds(_asistencias);
            AssignIds(_feriados);
            AssignIds(_liquidaciones);
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        private static void AssignIds<T>(List<T> items) where T : class
        {
            var prop = typeof(T).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            int next = items.Select(x => (int)prop.GetValue(x)!).DefaultIfEmpty(0).Max() + 1;
            foreach (var item in items)
            {
                if ((int)prop.GetValue(item)! == 0)
                    prop.SetValue(item, next++);
            }
        }
    }

    private sealed class InMemoryAreaRepository(List<Area> areas, List<Rol> roles, List<Empleado> empleados) : IAreaRepository
    {
        public Task<IReadOnlyList<Area>> GetAllAsync(bool soloActivas = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Area>>(areas.Where(a => !soloActivas || a.Activo).ToList());

        public Task<Area?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(areas.FirstOrDefault(a => a.Id == id));

        public Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default)
        {
            var norm = TextNormalizer.Normalize(nombre);
            return Task.FromResult(areas.Any(a => a.Id != excluirId && TextNormalizer.Normalize(a.Nombre) == norm));
        }

        public Task<bool> HasActiveRolesOrEmployeesAsync(int areaId, CancellationToken ct = default)
            => Task.FromResult(roles.Any(r => r.AreaId == areaId && r.Activo) || empleados.Any(e => e.AreaId == areaId && e.Activo));

        public Task AddAsync(Area area, CancellationToken ct = default)
        {
            if (area.Id == 0)
            {
                var next = areas.Select(a => a.Id).DefaultIfEmpty(0).Max() + 1;
                SetId(area, next);
            }
            areas.Add(area);
            return Task.CompletedTask;
        }

        public void Update(Area area) { }
    }

    private sealed class InMemoryRolRepository(List<Rol> roles, List<Empleado> empleados) : IRolRepository
    {
        public Task<IReadOnlyList<Rol>> GetAllAsync(int? areaId = null, bool soloActivos = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Rol>>(roles
                .Where(r => (!areaId.HasValue || r.AreaId == areaId.Value) && (!soloActivos || r.Activo))
                .ToList());

        public Task<Rol?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(roles.FirstOrDefault(r => r.Id == id));

        public Task<bool> ExistsByAreaAndNombreAsync(int areaId, string nombre, int? excluirId = null, CancellationToken ct = default)
        {
            var norm = TextNormalizer.Normalize(nombre);
            return Task.FromResult(roles.Any(r => r.AreaId == areaId && r.Id != excluirId && TextNormalizer.Normalize(r.Nombre) == norm));
        }

        public Task<bool> HasActiveEmployeesAsync(int rolId, CancellationToken ct = default)
            => Task.FromResult(empleados.Any(e => e.RolId == rolId && e.Activo));

        public Task<bool> HasAnyEmployeesAsync(int rolId, CancellationToken ct = default)
            => Task.FromResult(empleados.Any(e => e.RolId == rolId));

        public Task AddAsync(Rol rol, CancellationToken ct = default)
        {
            if (rol.Id == 0)
            {
                var next = roles.Select(r => r.Id).DefaultIfEmpty(0).Max() + 1;
                SetId(rol, next);
            }
            roles.Add(rol);
            return Task.CompletedTask;
        }

        public void Update(Rol rol) { }
    }

    private sealed class InMemoryEmpleadoRepository(List<Empleado> empleados) : IEmpleadoRepository
    {
        public Task<IReadOnlyList<Empleado>> GetAllWithDetailsAsync(int? areaId = null, string? busqueda = null, bool soloActivos = false, CancellationToken ct = default)
        {
            var query = empleados.AsEnumerable();
            if (areaId.HasValue) query = query.Where(e => e.AreaId == areaId.Value);
            if (soloActivos) query = query.Where(e => e.Activo);
            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                var norm = TextNormalizer.Normalize(busqueda);
                query = query.Where(e =>
                    TextNormalizer.Normalize(e.NombreCompleto).Contains(norm) ||
                    e.Dni.Contains(busqueda.Trim()) ||
                    e.Legajo.ToString().Contains(busqueda.Trim()));
            }
            return Task.FromResult<IReadOnlyList<Empleado>>(query.ToList());
        }

        public Task<Empleado?> GetByIdWithDetailsAsync(int id, CancellationToken ct = default)
            => Task.FromResult(empleados.FirstOrDefault(e => e.Id == id));

        public Task<IReadOnlyList<Empleado>> GetByIdsWithDetailsAsync(IEnumerable<int> ids, CancellationToken ct = default)
        {
            var set = ids.ToHashSet();
            return Task.FromResult<IReadOnlyList<Empleado>>(empleados.Where(e => set.Contains(e.Id)).ToList());
        }

        public Task<Empleado?> GetByLegajoAsync(int legajo, CancellationToken ct = default)
            => Task.FromResult(empleados.FirstOrDefault(e => e.Legajo == legajo));

        public Task<bool> ExistsByLegajoAsync(int legajo, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(empleados.Any(e => e.Legajo == legajo && e.Id != excluirId));

        public Task<bool> ExistsByDniAsync(string dni, int? excluirId = null, CancellationToken ct = default)
            => Task.FromResult(empleados.Any(e => e.Dni == dni && e.Id != excluirId));

        public Task AddAsync(Empleado empleado, CancellationToken ct = default)
        {
            if (empleado.Id == 0)
            {
                var next = empleados.Select(e => e.Id).DefaultIfEmpty(0).Max() + 1;
                SetId(empleado, next);
            }
            empleados.Add(empleado);
            return Task.CompletedTask;
        }

        public void Update(Empleado empleado) { }
    }

    private sealed class InMemoryConceptoSalarialRepository(List<ConceptoSalarial> conceptos) : IConceptoSalarialRepository
    {
        public Task<IReadOnlyList<ConceptoSalarial>> GetAllAsync(bool soloActivos = false, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(conceptos.Where(c => !soloActivos || c.Activo).ToList());

        public Task<IReadOnlyList<ConceptoSalarial>> GetGlobalesActivosAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(conceptos.Where(c => c.Activo && c.EsGlobal).ToList());

        public Task<IReadOnlyList<ConceptoSalarial>> GetNoGlobalesActivosAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ConceptoSalarial>>(conceptos.Where(c => c.Activo && !c.EsGlobal).ToList());

        public Task<ConceptoSalarial?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(conceptos.FirstOrDefault(c => c.Id == id));

        public Task<IReadOnlyList<ConceptoSalarial>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
        {
            var set = ids.ToHashSet();
            return Task.FromResult<IReadOnlyList<ConceptoSalarial>>(conceptos.Where(c => set.Contains(c.Id)).ToList());
        }

        public Task<bool> ExistsByNombreAsync(string nombre, int? excluirId = null, CancellationToken ct = default)
        {
            var norm = TextNormalizer.Normalize(nombre);
            return Task.FromResult(conceptos.Any(c => c.Id != excluirId && TextNormalizer.Normalize(c.Nombre) == norm));
        }

        public Task AddAsync(ConceptoSalarial concepto, CancellationToken ct = default)
        {
            if (concepto.Id == 0)
            {
                var next = conceptos.Select(c => c.Id).DefaultIfEmpty(0).Max() + 1;
                SetId(concepto, next);
            }
            conceptos.Add(concepto);
            return Task.CompletedTask;
        }

        public void Update(ConceptoSalarial concepto) { }
    }

    private sealed class InMemoryAsistenciaRepository(List<Asistencia> asistencias) : IAsistenciaRepository
    {
        public Task<IReadOnlyList<Asistencia>> GetByPeriodoAsync(int? anio = null, int? mes = null, int? empleadoId = null, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Asistencia>>(asistencias.ToList());

        public Task<IReadOnlyList<Asistencia>> GetByEmpleadosYPeriodoAsync(IEnumerable<int> empleadoIds, int anio, int mes, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Asistencia>>(asistencias.ToList());

        public Task<bool> ExistsAsync(int empleadoId, DateOnly fecha, CancellationToken ct = default)
            => Task.FromResult(asistencias.Any(a => a.EmpleadoId == empleadoId && a.Fecha == fecha));

        public Task AddAsync(Asistencia asistencia, CancellationToken ct = default)
        {
            asistencias.Add(asistencia);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<Asistencia> items, CancellationToken ct = default)
        {
            asistencias.AddRange(items);
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryFeriadoRepository(List<Feriado> feriados) : IFeriadoRepository
    {
        public Task<IReadOnlyList<Feriado>> GetAllAsync(int? anio = null, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Feriado>>(feriados.Where(f => !anio.HasValue || f.Fecha.Year == anio.Value).ToList());

        public Task<Feriado?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(feriados.FirstOrDefault(f => f.Id == id));

        public Task<bool> ExistsByFechaAsync(DateOnly fecha, CancellationToken ct = default)
            => Task.FromResult(feriados.Any(f => f.Fecha == fecha));

        public Task AddAsync(Feriado feriado, CancellationToken ct = default)
        {
            if (feriado.Id == 0)
            {
                var next = feriados.Select(f => f.Id).DefaultIfEmpty(0).Max() + 1;
                SetId(feriado, next);
            }
            feriados.Add(feriado);
            return Task.CompletedTask;
        }

        public void Delete(Feriado feriado) => feriados.Remove(feriado);
    }

    private sealed class InMemoryLiquidacionRepository(List<Liquidacion> liquidaciones) : ILiquidacionRepository
    {
        public Task<IReadOnlyList<Liquidacion>> GetAllAsync(int? anio = null, int? mes = null, int? empleadoId = null, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Liquidacion>>(liquidaciones.ToList());

        public Task<Liquidacion?> GetByIdWithDetallesAsync(int id, CancellationToken ct = default)
            => Task.FromResult(liquidaciones.FirstOrDefault(l => l.Id == id));

        public Task<IReadOnlyList<int>> GetEmpleadoIdsLiquidadosEnPeriodoAsync(int anio, int mes, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<int>>(liquidaciones.Where(l => l.Anio == anio && l.Mes == mes).Select(l => l.EmpleadoId).ToList());

        public Task<bool> ExistsAsync(int empleadoId, int anio, int mes, CancellationToken ct = default)
            => Task.FromResult(liquidaciones.Any(l => l.EmpleadoId == empleadoId && l.Anio == anio && l.Mes == mes));

        public Task AddAsync(Liquidacion liquidacion, CancellationToken ct = default)
        {
            liquidaciones.Add(liquidacion);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<Liquidacion> items, CancellationToken ct = default)
        {
            liquidaciones.AddRange(items);
            return Task.CompletedTask;
        }

        public void Delete(Liquidacion liquidacion) => liquidaciones.Remove(liquidacion);
    }
}
