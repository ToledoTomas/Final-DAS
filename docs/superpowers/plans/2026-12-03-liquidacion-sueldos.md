# Sistema de Liquidación de Sueldos Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Construir desde cero la aplicación .NET de escritorio para *Infusiones del Litoral S.A.* que gestiona áreas, roles, empleados, conceptos salariales y feriados, importa `Registros.xlsx` y ejecuta liquidaciones mensuales transaccionales con cálculo automático de demoras, horas extras y recibos históricos inmutables.

**Architecture:** Clean Architecture pragmática en 4 proyectos (`Domain`, `Application`, `Infrastructure`, `WinForms`) más `Tests` (xUnit). El dominio encapsula entidades ricas y estrategias GoF de cálculo sin dependencias externas; `Application` expone servicios por caso de uso, puertos (`IUnitOfWork`, repositorios, `IExcelImportReader`) y `Result<T>`; `Infrastructure` implementa EF Core 10 sobre SQL Server (con transacciones reales, migraciones y seed idempotente) y lectura Excel con `ClosedXML`; `WinForms` actúa como proyecto de inicio y Composition Root con DI y `IViewFactory`.

**Tech Stack:** .NET 10 (`net10.0` / `net10.0-windows` con `EnableWindowsTargeting=true`), C# 14, Entity Framework Core 10 + SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`), `ClosedXML`, `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Configuration.Json`, `xUnit`, `Microsoft.EntityFrameworkCore.Sqlite` (tests de integración relacionales).

**Spec:** `docs/superpowers/specs/2026-12-03-liquidacion-sueldos-design.md`

## Global Constraints

- **Target Frameworks:** `net10.0` en `Domain`, `Application`, `Infrastructure`, `Tests`; `net10.0-windows` con `<UseWindowsForms>true</UseWindowsForms>` y `<EnableWindowsTargeting>true</EnableWindowsTargeting>` en `WinForms` (compatible con Visual Studio 2026).
- **Regla de dependencias:** `Domain` cero dependencias externas; `Application` solo `Domain`; `Infrastructure` solo `Application` + `Domain` + EF Core SqlServer + ClosedXML; `WinForms` referencia `Infrastructure` únicamente en `Program.cs` (Composition Root), y sus vistas/formularios dependen solo de `Application`.
- **Proyecto de inicio:** `InfusionesLitoral.WinForms`.
- **Base de datos por defecto:** SQL Server vía `appsettings.json` con `Server=(localdb)\MSSQLLocalDB;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;`, migraciones Code-First (`Database.MigrateAsync()`) y seed idempotente al arrancar.
- **Sin Excel instalado:** lectura de `.xlsx` exclusivamente con `ClosedXML` (prohibido COM Interop).
- **Integridad relacional obligatoria:** unicidad `Areas(Nombre)`, `Roles(AreaId, Nombre)`, `Empleados(Legajo)`, `Empleados(Dni)`, `ConceptosSalariales(Nombre)`, `Asistencias(EmpleadoId, Fecha)`, `Feriados(Fecha)`, `Liquidaciones(EmpleadoId, Anio, Mes)`, más FK compuesta `Empleados(RolId, AreaId) -> Roles(Id, AreaId)`.
- **Reglas exactas del PDF/Excel:** sueldo diario = `SueldoBase / 30m`; demora en días hábiles si `HoraEntrada >= 08:15` → descuento `10%` del sueldo diario; valor hora normal = `SueldoBase / 200m`; extras Lun–Vie no feriado post `17:00` al `1.5m` proporcional; extras Sáb/Dom/Feriados todas las horas trabajadas al `2.0m`; redondeo monetario `Math.Round(v, 2, MidpointRounding.AwayFromZero)`; fórmula exacta `SueldoNeto = SueldoBase + TotalAdicionales + TotalHorasExtras - TotalDeducciones - TotalDescuentosDemoras`.
- **Sin login ni exportación PDF:** fuera de alcance.
- **Tooling Linux:** si `dotnet` no está en `PATH`, usar `$HOME/.dotnet/dotnet` (instalado en Task 1 con `dotnet-install.sh --channel 9.0`).

## Review Focus

1. **Excel con formatos alternativos, filas en blanco o encabezados sin tildes** (fechas/horas como texto `"02/11/2026"` / `"08:20"`, columna `"Area"` sin tilde, filas vacías al final o falta de hoja requerida): debe normalizar encabezados, ignorar filas vacías y devolver errores claros por fila/archivo sin excepciones no controladas. *(Pin en Task 7).*
2. **Integridad al desactivar o reasignar entidades referenciadas** (baja de Área con roles/empleados activos, baja o cambio de `AreaId` de Rol con empleados asignados, cambio de `Rol.SueldoBase` o desactivación de Concepto tras liquidar): debe rechazar operaciones inválidas y mantener intactos los recibos históricos. *(Pin en Tasks 4 y 6).*
3. **Feriado en día hábil con llegada tarde y turno hábil que inicia después de las 17:00** (ej. feriado viernes 20/11 de `08:30` a `13:00` → 0 demoras y 4,5 hs al 100%; día hábil `18:00` a `20:00` → 2 hs al 50%, no 3 hs): no debe aplicar demora en feriados ni sobre-contar horas extras antes de `HoraEntrada`. *(Pin en Task 3).*
4. **Atomicidad transaccional ante fallo a mitad de un lote de liquidación**: si falla la persistencia o aparece un duplicado en el segundo empleado de un lote, `RollbackAsync` debe revertir toda la transacción dejando 0 liquidaciones parciales. *(Pin en Tasks 5 y 6).*
5. **Deduplicación de conceptos globales/asignados y sueldo neto negativo extremo**: un concepto asignado en `EmpleadoConcepto` que luego se marca `EsGlobal = true` nunca debe cobrarse/descontarse dos veces; un concepto `Activo = false` se ignora; y si deducciones + demoras superan el bruto, el neto conserva el valor exacto sin truncarse silenciosamente. *(Pin en Task 3).*

---

## File Structure

```text
.gitignore
README.md
InfusionesLitoral.sln
src/
  InfusionesLitoral.Domain/
    InfusionesLitoral.Domain.csproj
    Exceptions/DomainException.cs
    Enums/TipoConcepto.cs
    Enums/TipoCalculoConcepto.cs
    Enums/CategoriaDetalleLiquidacion.cs
    Entities/Area.cs
    Entities/Rol.cs
    Entities/Empleado.cs
    Entities/ConceptoSalarial.cs
    Entities/EmpleadoConcepto.cs
    Entities/Asistencia.cs
    Entities/Feriado.cs
    Entities/Liquidacion.cs
    Entities/LiquidacionDetalle.cs
    Services/ICalculadoraConcepto.cs
    Services/CalculadoraMontoFijoStrategy.cs
    Services/CalculadoraPorcentajeStrategy.cs
    Services/CalculadoraConceptoResolver.cs
    Services/ICalculadoraDemoras.cs
    Services/CalculadoraDemorasEstandar.cs
    Services/ICalculadoraHorasExtras.cs
    Services/CalculadoraHorasExtrasEstandar.cs
    Services/MotorLiquidacion.cs
  InfusionesLitoral.Application/
    InfusionesLitoral.Application.csproj
    Common/Result.cs
    Common/TextNormalizer.cs
    Interfaces/IUnitOfWork.cs
    Interfaces/IAreaRepository.cs
    Interfaces/IRolRepository.cs
    Interfaces/IEmpleadoRepository.cs
    Interfaces/IConceptoSalarialRepository.cs
    Interfaces/IAsistenciaRepository.cs
    Interfaces/IFeriadoRepository.cs
    Interfaces/ILiquidacionRepository.cs
    Interfaces/IExcelImportReader.cs
    DTOs/AreaDtos.cs
    DTOs/RolDtos.cs
    DTOs/EmpleadoDtos.cs
    DTOs/ConceptoDtos.cs
    DTOs/FeriadoDtos.cs
    DTOs/AsistenciaDtos.cs
    DTOs/ImportacionDtos.cs
    DTOs/LiquidacionDtos.cs
    Services/AreaService.cs
    Services/RolService.cs
    Services/EmpleadoService.cs
    Services/ConceptoSalarialService.cs
    Services/FeriadoService.cs
    Services/ImportacionExcelService.cs
    Services/LiquidacionService.cs
  InfusionesLitoral.Infrastructure/
    InfusionesLitoral.Infrastructure.csproj
    DependencyInjection.cs
    Persistence/AppDbContext.cs
    Persistence/DesignTimeDbContextFactory.cs
    Persistence/UnitOfWork.cs
    Persistence/DataSeeder.cs
    Persistence/Configurations/AreaConfiguration.cs
    Persistence/Configurations/RolConfiguration.cs
    Persistence/Configurations/EmpleadoConfiguration.cs
    Persistence/Configurations/ConceptoSalarialConfiguration.cs
    Persistence/Configurations/EmpleadoConceptoConfiguration.cs
    Persistence/Configurations/AsistenciaConfiguration.cs
    Persistence/Configurations/FeriadoConfiguration.cs
    Persistence/Configurations/LiquidacionConfiguration.cs
    Persistence/Configurations/LiquidacionDetalleConfiguration.cs
    Persistence/Migrations/<timestamp>_InitialCreate.cs
    Persistence/Migrations/AppDbContextModelSnapshot.cs
    Repositories/AreaRepository.cs
    Repositories/RolRepository.cs
    Repositories/EmpleadoRepository.cs
    Repositories/ConceptoSalarialRepository.cs
    Repositories/AsistenciaRepository.cs
    Repositories/FeriadoRepository.cs
    Repositories/LiquidacionRepository.cs
    Excel/ClosedXmlExcelImportReader.cs
  InfusionesLitoral.WinForms/
    InfusionesLitoral.WinForms.csproj
    appsettings.json
    Program.cs
    Navigation/IViewFactory.cs
    Navigation/ViewFactory.cs
    Navigation/UiTheme.cs
    MainForm.cs
    Views/AreasRolesView.cs
    Views/EmpleadosView.cs
    Views/ConceptosView.cs
    Views/FeriadosView.cs
    Views/ImportacionExcelView.cs
    Views/LiquidacionView.cs
    Views/RecibosView.cs
tests/
  InfusionesLitoral.Tests/
    InfusionesLitoral.Tests.csproj
    Architecture/CleanArchitectureTests.cs
    Domain/EntidadesDominioTests.cs
    Domain/MotorLiquidacionTests.cs
    Application/AdministracionServicesTests.cs
    Application/LiquidacionServiceTests.cs
    Application/ImportacionExcelServiceTests.cs
    Infrastructure/PersistenceIntegrationTests.cs
    Infrastructure/ExcelRegistrosIntegrationTests.cs
    WinForms/DependencyInjectionGraphTests.cs
```

---

### Task 1: Inicialización de Git, SDK .NET 10 y Solución Clean Architecture

**Files:**
- Create: `.gitignore`
- Create: `InfusionesLitoral.sln`
- Create: `src/InfusionesLitoral.Domain/InfusionesLitoral.Domain.csproj`
- Create: `src/InfusionesLitoral.Application/InfusionesLitoral.Application.csproj`
- Create: `src/InfusionesLitoral.Infrastructure/InfusionesLitoral.Infrastructure.csproj`
- Create: `src/InfusionesLitoral.WinForms/InfusionesLitoral.WinForms.csproj`
- Create: `tests/InfusionesLitoral.Tests/InfusionesLitoral.Tests.csproj`
- Test: `tests/InfusionesLitoral.Tests/Architecture/CleanArchitectureTests.cs`

**Interfaces:**
- Consumes: ninguna.
- Produces: solución compilable `InfusionesLitoral.sln` con los 5 proyectos, referencias de proyecto según regla de dependencias y paquetes NuGet (`Microsoft.EntityFrameworkCore.SqlServer` 9.x, `Microsoft.EntityFrameworkCore.Design` 9.x, `ClosedXML` 0.104.x/0.105.x, `Microsoft.Extensions.DependencyInjection` 9.x, `Microsoft.Extensions.Configuration.Json` 9.x, `xunit`, `Microsoft.EntityFrameworkCore.Sqlite` 9.x).

- [ ] **Step 1: Verificar/instalar .NET 10 SDK y crear repositorio Git + `.gitignore`**

Si `dotnet --list-sdks` no muestra `9.0`, instalar localmente con `curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 9.0 --install-dir "$HOME/.dotnet"` y usar `export PATH="$HOME/.dotnet:$PATH"`. Inicializar `git init`, crear `.gitignore` estándar de .NET (`bin/`, `obj/`, `.vs/`, `*.user`, `*.suo`, `TestResults/`) sin ignorar `FINAL 2026 DAS.pdf`, `Registros.xlsx` ni `docs/`.

- [ ] **Step 2: Crear `InfusionesLitoral.sln` y los 5 proyectos con sus dependencias exactas**

Crear `classlib` (`net10.0`) para `Domain`, `Application`, `Infrastructure`; `winforms` (`net10.0-windows`, `<EnableWindowsTargeting>true</EnableWindowsTargeting>`) para `WinForms`; `xunit` (`net10.0`) para `Tests`.
Agregar referencias:
- `Application` → `Domain`
- `Infrastructure` → `Application`, `Domain`
- `WinForms` → `Application`, `Infrastructure`
- `Tests` → `Domain`, `Application`, `Infrastructure`
*(Mantener `Tests` en `net10.0` puro para que ejecute en Linux sin runtime desktop de Windows; la verificación de DI de Task 8 valida `AddInfrastructure` + `AddApplicationServices` y `dotnet build` valida `WinForms` con `EnableWindowsTargeting=true`.)*

Instalar paquetes NuGet:
- `Infrastructure`: `Microsoft.EntityFrameworkCore.SqlServer` (10.*), `Microsoft.EntityFrameworkCore.Design` (10.*), `ClosedXML`
- `WinForms`: `Microsoft.Extensions.DependencyInjection` (10.*), `Microsoft.Extensions.Configuration.Json` (10.*)
- `Tests`: `Microsoft.EntityFrameworkCore.Sqlite` (10.*)

- [ ] **Step 3: Escribir el test de arquitectura (TDD)**

Crear `tests/InfusionesLitoral.Tests/Architecture/CleanArchitectureTests.cs` verificando vía `Assembly.GetReferencedAssemblies()` que:
- `Domain` no referencia `Application`, `Infrastructure`, `WinForms`, `Microsoft.EntityFrameworkCore`, `ClosedXML` ni `System.Windows.Forms`.
- `Application` no referencia `Infrastructure`, `WinForms`, `Microsoft.EntityFrameworkCore`, `ClosedXML` ni `System.Windows.Forms`.

```csharp
[Fact]
public void Domain_NoDebeDependerDeCapasExternasNiLibreriasDeInfraestructura()
{
    var refs = typeof(InfusionesLitoral.Domain.AssemblyMarker).Assembly
        .GetReferencedAssemblies().Select(a => a.Name!).ToList();
    Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.Application"));
    Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.Infrastructure"));
    Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore"));
    Assert.DoesNotContain(refs, r => r.StartsWith("ClosedXML"));
    Assert.DoesNotContain(refs, r => r.StartsWith("System.Windows.Forms"));
}

[Fact]
public void Application_NoDebeDependerDeInfraestructuraNiWinForms()
{
    var refs = typeof(InfusionesLitoral.Application.AssemblyMarker).Assembly
        .GetReferencedAssemblies().Select(a => a.Name!).ToList();
    Assert.DoesNotContain(refs, r => r.StartsWith("InfusionesLitoral.Infrastructure"));
    Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore"));
    Assert.DoesNotContain(refs, r => r.StartsWith("ClosedXML"));
    Assert.DoesNotContain(refs, r => r.StartsWith("System.Windows.Forms"));
}
```

- [ ] **Step 4: Ejecutar `dotnet test` para confirmar fallo inicial (sin `AssemblyMarker`)**

Run: `dotnet test InfusionesLitoral.sln`
Expected: FAIL de compilación porque `AssemblyMarker` no existe aún.

- [ ] **Step 5: Agregar `AssemblyMarker` en `Domain` y `Application` y verificar build + test**

Crear `public static class AssemblyMarker { }` en `src/InfusionesLitoral.Domain/AssemblyMarker.cs` y `src/InfusionesLitoral.Application/AssemblyMarker.cs`.
Run: `dotnet build InfusionesLitoral.sln && dotnet test InfusionesLitoral.sln`
Expected: Build succeeded (5 proyectos, incluyendo `WinForms` con `EnableWindowsTargeting=true`) y 2 tests PASS.

- [ ] **Step 6: Commit**

```bash
git add .gitignore InfusionesLitoral.sln src/ tests/ docs/
git commit -m "chore: scaffold Clean Architecture solution on .NET 10"
```

---

### Task 2: Entidades del Dominio e Invariantes

**Files:**
- Create: `src/InfusionesLitoral.Domain/Exceptions/DomainException.cs`
- Create: `src/InfusionesLitoral.Domain/Enums/TipoConcepto.cs`
- Create: `src/InfusionesLitoral.Domain/Enums/TipoCalculoConcepto.cs`
- Create: `src/InfusionesLitoral.Domain/Enums/CategoriaDetalleLiquidacion.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/Area.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/Rol.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/Empleado.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/ConceptoSalarial.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/EmpleadoConcepto.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/Asistencia.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/Feriado.cs`
- Test: `tests/InfusionesLitoral.Tests/Domain/EntidadesDominioTests.cs`

**Interfaces:**
- Consumes: Task 1 (`InfusionesLitoral.Domain`).
- Produces:
  - `DomainException(string message)`
  - `enum TipoConcepto { Adicional = 1, Deduccion = 2 }`
  - `enum TipoCalculoConcepto { MontoFijo = 1, Porcentaje = 2 }`
  - `enum CategoriaDetalleLiquidacion { SueldoBase = 1, Adicional = 2, HorasExtras50 = 3, HorasExtras100 = 4, Deduccion = 5, DescuentoDemora = 6 }`
  - `Area`: `Area(string nombre)`, `ActualizarNombre(string nombre)`, `Activar()`, `Desactivar()`, props `Id`, `Nombre`, `Activo`, `IReadOnlyCollection<Rol> Roles`.
  - `Rol`: `Rol(string nombre, int areaId, decimal sueldoBase)`, `Rol(string nombre, Area area, decimal sueldoBase)`, `Actualizar(string nombre, decimal sueldoBase)`, `CambiarArea(int nuevoAreaId)`, `Activar()`, `Desactivar()`, props `Id`, `Nombre`, `AreaId`, `Area?`, `SueldoBase`, `Activo`.
  - `Empleado`: `Empleado(int legajo, string dni, string nombre, string apellido, DateOnly fechaIngreso, Area area, Rol rol)`, `ActualizarDatosPersonales(string dni, string nombre, string apellido, DateOnly fechaIngreso)`, `AsignarPuesto(Area area, Rol rol)`, `Activar()`, `Desactivar()`, `decimal ObtenerSueldoBase()`, props `Id`, `Legajo`, `Dni`, `Nombre`, `Apellido`, `NombreCompleto`, `FechaIngreso`, `AreaId`, `Area`, `RolId`, `Rol`, `Activo`, `ICollection<EmpleadoConcepto> ConceptosAsignados`.
    - Validación `AsignarPuesto(Area area, Rol rol)`: si `area.Id > 0 && rol.AreaId > 0`, exige `rol.AreaId == area.Id`; si aún no están persistidos (`Id == 0`), exige `ReferenceEquals(rol.Area, area)`. En caso contrario lanza `DomainException`.
  - `ConceptoSalarial`: `ConceptoSalarial(string nombre, TipoConcepto tipo, TipoCalculoConcepto tipoCalculo, decimal valor, bool esGlobal)`, `Actualizar(...)`, `Activar()`, `Desactivar()`.
  - `EmpleadoConcepto`: `EmpleadoConcepto(int empleadoId, int conceptoSalarialId)` + navegaciones `Empleado?`, `ConceptoSalarial?`.
  - `Asistencia`: `Asistencia(int empleadoId, DateOnly fecha, TimeOnly horaEntrada, TimeOnly horaSalida)` (invariante `horaSalida > horaEntrada`).
  - `Feriado`: `Feriado(DateOnly fecha, string descripcion)`, `ActualizarDescripcion(string descripcion)`.
  - Todas las entidades incluyen constructor `protected` sin parámetros para EF Core.

- [ ] **Step 1: Escribir tests unitarios fallando en `tests/InfusionesLitoral.Tests/Domain/EntidadesDominioTests.cs`**

Cubrir exactamente:
- `Area_NombreVacio_LanzaDomainException`
- `Rol_SueldoBaseCeroONegativo_LanzaDomainException`
- `Empleado_RolDeOtraArea_LanzaDomainException` (ej. `Area` Producción Id=1 con `Rol` de Logística AreaId=2)
- `Empleado_DniInvalidoOLegajoNoPositivo_LanzaDomainException` (DNI no numérico o <7 / >9 dígitos; legajo <= 0)
- `Empleado_FechaIngresoFutura_LanzaDomainException` (comparando con `DateOnly.FromDateTime(DateTime.Today)`)
- `Empleado_ObtenerSueldoBase_DevuelveSueldoDelRolAsignado`
- `ConceptoSalarial_PorcentajeMayorA100ONoPositivo_LanzaDomainException` (0, -5, 100.01)
- `ConceptoSalarial_MontoFijoValidoYPorcentajeValido_CreaCorrectamente`
- `Asistencia_HoraSalidaMenorOIgualAEntrada_LanzaDomainException`
- `Feriado_DescripcionVacia_LanzaDomainException`

- [ ] **Step 2: Ejecutar tests para verificar que fallan**

Run: `dotnet test --filter EntidadesDominioTests`
Expected: FAIL (tipos aún no existen).

- [ ] **Step 3: Implementar excepciones, enums y las 7 entidades en `src/InfusionesLitoral.Domain/`**

Implementar cada entidad con setters privados, validaciones centralizadas en métodos/constructores (trim de strings, regex `^\d{7,9}$` para DNI, validación `rol.AreaId == area.Id` en `Empleado` usando el `AreaId` del rol y `area.Id`, y validaciones de rango). No almacenar `SueldoBase` como columna en `Empleado`.

- [ ] **Step 4: Ejecutar tests y confirmar que pasan**

Run: `dotnet test --filter EntidadesDominioTests`
Expected: PASS (100% de tests en verde).

- [ ] **Step 5: Commit**

```bash
git add src/InfusionesLitoral.Domain/ tests/InfusionesLitoral.Tests/Domain/EntidadesDominioTests.cs
git commit -m "feat(domain): add core entities and domain invariants"
```

---

### Task 3: Motor de Cálculo de Liquidación (Strategy GoF + `Liquidacion` / `LiquidacionDetalle`)

**Files:**
- Create: `src/InfusionesLitoral.Domain/Entities/Liquidacion.cs`
- Create: `src/InfusionesLitoral.Domain/Entities/LiquidacionDetalle.cs`
- Create: `src/InfusionesLitoral.Domain/Services/ICalculadoraConcepto.cs`
- Create: `src/InfusionesLitoral.Domain/Services/CalculadoraMontoFijoStrategy.cs`
- Create: `src/InfusionesLitoral.Domain/Services/CalculadoraPorcentajeStrategy.cs`
- Create: `src/InfusionesLitoral.Domain/Services/CalculadoraConceptoResolver.cs`
- Create: `src/InfusionesLitoral.Domain/Services/ICalculadoraDemoras.cs`
- Create: `src/InfusionesLitoral.Domain/Services/CalculadoraDemorasEstandar.cs`
- Create: `src/InfusionesLitoral.Domain/Services/ICalculadoraHorasExtras.cs`
- Create: `src/InfusionesLitoral.Domain/Services/CalculadoraHorasExtrasEstandar.cs`
- Create: `src/InfusionesLitoral.Domain/Services/MotorLiquidacion.cs`
- Test: `tests/InfusionesLitoral.Tests/Domain/MotorLiquidacionTests.cs`

**Interfaces:**
- Consumes: Task 2 (`Empleado`, `ConceptoSalarial`, `Asistencia`, `Feriado`, enums, `DomainException`).
- Produces:
  - `Liquidacion`: props `Id`, `EmpleadoId`, `Empleado?`, `Anio`, `Mes`, `FechaLiquidacion`, `AreaNombre`, `RolNombre`, `SueldoBase`, `TotalAdicionales`, `TotalHorasExtras`, `TotalDeducciones`, `TotalDescuentosDemoras`, `SueldoNeto`, `IReadOnlyCollection<LiquidacionDetalle> Detalles`.
  - `LiquidacionDetalle`: props `Id`, `LiquidacionId`, `Descripcion`, `Categoria`, `Cantidad` (`decimal?`), `ValorUnitario` (`decimal?`), `Importe`, `ConceptoSalarialId` (`int?`).
  - `ICalculadoraConcepto`: `TipoCalculoConcepto TipoSoportado { get; }`, `decimal Calcular(decimal sueldoBase, ConceptoSalarial concepto)`.
  - `CalculadoraConceptoResolver(IEnumerable<ICalculadoraConcepto> estrategias)`: `decimal Calcular(decimal sueldoBase, ConceptoSalarial concepto)`.
  - `ResultadoDemoras(int DiasConDemora, decimal ValorDescuentoDiario, decimal TotalDescuento)` y `ICalculadoraDemoras`: `ResultadoDemoras Calcular(decimal sueldoBase, IEnumerable<Asistencia> asistencias, IReadOnlySet<DateOnly> feriados)`.
  - `ResultadoHorasExtras(decimal Horas50, decimal ValorHora50, decimal Total50, decimal Horas100, decimal ValorHora100, decimal Total100)` y `ICalculadoraHorasExtras`: `ResultadoHorasExtras Calcular(decimal sueldoBase, IEnumerable<Asistencia> asistencias, IReadOnlySet<DateOnly> feriados)`.
  - `MotorLiquidacion(CalculadoraConceptoResolver, ICalculadoraDemoras, ICalculadoraHorasExtras)`: `Liquidacion Calcular(Empleado empleado, int anio, int mes, IEnumerable<ConceptoSalarial> conceptosGlobales, IEnumerable<Asistencia> asistenciasDelPeriodo, IReadOnlySet<DateOnly> feriados, DateTime fechaLiquidacion)`.

- [ ] **Step 1: Escribir tests unitarios fallando en `tests/InfusionesLitoral.Tests/Domain/MotorLiquidacionTests.cs`**

Incluir los casos exactos del PDF, `Registros.xlsx` y los puntos 3 y 5 de **Review Focus**:
1. `EjemploPdf_Demoras_SueldoBase900000_DosDiasConDemora_Descuenta6000` (`08:20` dos días → `$3.000` x 2 = `$6.000`).
2. `Demoras_LimiteExacto_0810NoDescuenta_0815SiDescuenta` (`07:55`, `08:05`, `08:10` → 0; `08:15`, `08:18`, `08:25` → 3 días = `$9.000`).
3. `EjemploPdf_HorasExtrasDiaHabil_SueldoBase900000_2Horas_Suma13500` (`08:00–19:00` → valor hora `$4.500`, 50% `$6.750`, total `$13.500`).
4. `HorasExtras_FraccionMediaHora_1730Y1830_CalculaProporcionalExacto` (`17:30` = `0.5m` hs, `18:30` = `1.5m` hs → 2 hs totales).
5. `HorasExtras_SabadoYDomingo_TodasLasHorasTrabajadasAl100` (`2026-11-07` `08:00–13:00` → 5 hs × `$9.000` = `$45.000`).
6. `ReviewFocus_FeriadoEnDiaHabilConEntradaTardia_NoDescuentaDemoraYTodasLasHorasAl100` (`2026-11-20` feriado viernes `08:30–13:00` → 0 demoras, `4.5m` hs al 100% = `$40.500`).
7. `ReviewFocus_DiaHabilEntradaPosteriorA1700_SoloCuentaHorasTrabajadas` (`18:00–20:00` en día hábil → `Horas50 == 2m`, no `3m`; y como `18:00 >= 08:15` en día hábil, `DiasConDemora == 1` según la regla literal del PDF).
8. `MismoDiaHabil_DemoraYHoraExtraSimultanea_Legajo1011` (`2026-11-03` `08:25–17:30` con `$900.000` → demora `$3.000` + `0.5m` hs al 50% `$3.375`).
9. `ReviewFocus_ConceptoAsignadoQueTambienEsGlobal_NoSeDuplica_YConceptoInactivoSeIgnora` (un concepto global también presente en `empleado.ConceptosAsignados` aparece exactamente 1 vez en `Detalles`; concepto inactivo 0 veces).
10. `Conceptos_FijosYPorcentuales_AdicionalesYDeducciones_CalculaSueldoNetoExacto` (Jubilación 11%, Obra Social 3%, Presentismo 8.33% + Viáticos $50.000 fijo sobre `$900.000`, redondeado `AwayFromZero`).
11. `SinAsistenciasEnPeriodo_CobraSueldoBaseYConceptos_ExtrasYDemorasCero`.
12. `ReviewFocus_DeduccionesMayoresAlBruto_ConservaSueldoNetoNegativoExacto` (deducciones que superan bruto → fórmula exacta sin clamp a 0).
13. `SnapshotInmutable_ModificarRolSueldoBaseDespues_NoAlteraLiquidacionGenerada`.

- [ ] **Step 2: Ejecutar tests para verificar que fallan**

Run: `dotnet test --filter MotorLiquidacionTests`
Expected: FAIL (clases aún no existen).

- [ ] **Step 3: Implementar `Liquidacion`, `LiquidacionDetalle`, estrategias GoF y `MotorLiquidacion`**

Reglas exactas:
- Redondeo por línea: `Math.Round(valor, 2, MidpointRounding.AwayFromZero)`.
- `CalculadoraDemorasEstandar`: filtra asistencias donde `a.Fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !feriados.Contains(a.Fecha)` y `a.HoraEntrada >= new TimeOnly(8, 15)`. `valorDiario = Math.Round((sueldoBase / 30m) * 0.10m, 2, MidpointRounding.AwayFromZero)`; `total = Math.Round(dias * (sueldoBase / 30m) * 0.10m, 2, MidpointRounding.AwayFromZero)`.
- `CalculadoraHorasExtrasEstandar`: `valorHoraNormal = sueldoBase / 200m`; fin de semana o feriado → `horas100 += (decimal)(a.HoraSalida - a.HoraEntrada).TotalHours`; día hábil con `a.HoraSalida > new TimeOnly(17, 0)` → `inicio = a.HoraEntrada > new TimeOnly(17, 0) ? a.HoraEntrada : new TimeOnly(17, 0)`, `horas50 += (decimal)(a.HoraSalida - inicio).TotalHours`. `valorHora50 = Math.Round(valorHoraNormal * 1.5m, 2, MidpointRounding.AwayFromZero)`, `valorHora100 = Math.Round(valorHoraNormal * 2.0m, 2, MidpointRounding.AwayFromZero)`, `total50 = Math.Round(horas50 * valorHoraNormal * 1.5m, 2, MidpointRounding.AwayFromZero)`, `total100 = Math.Round(horas100 * valorHoraNormal * 2.0m, 2, MidpointRounding.AwayFromZero)`.
- `MotorLiquidacion`: valida `anio` (`2000..2100`), `mes` (`1..12`), `empleado.Activo`, deduplica conceptos activos (`conceptosGlobales` ∪ `empleado.ConceptosAsignados.Select(ec => ec.ConceptoSalarial)`) por clave `(c.Id > 0 ? $"ID:{c.Id}" : $"NAME:{c.Nombre.Trim().ToUpperInvariant()}")` para funcionar tanto con entidades persistidas como en tests en memoria, construye `Liquidacion` con snapshot de `Area.Nombre`, `Rol.Nombre`, `Rol.SueldoBase` y todas las líneas de `LiquidacionDetalle`.

- [ ] **Step 4: Ejecutar tests y confirmar que pasan**

Run: `dotnet test --filter MotorLiquidacionTests`
Expected: PASS (13+ tests en verde).

- [ ] **Step 5: Commit**

```bash
git add src/InfusionesLitoral.Domain/ tests/InfusionesLitoral.Tests/Domain/MotorLiquidacionTests.cs
git commit -m "feat(domain): implement payroll calculation strategies and immutable liquidation model"
```

---

### Task 4: Capa de Aplicación — `Result<T>`, Puertos, DTOs y Servicios de Administración (ABM)

**Files:**
- Create: `src/InfusionesLitoral.Application/Common/Result.cs`
- Create: `src/InfusionesLitoral.Application/Common/TextNormalizer.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IUnitOfWork.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IAreaRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IRolRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IEmpleadoRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IConceptoSalarialRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IAsistenciaRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IFeriadoRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/ILiquidacionRepository.cs`
- Create: `src/InfusionesLitoral.Application/Interfaces/IExcelImportReader.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/AreaDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/RolDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/EmpleadoDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/ConceptoDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/FeriadoDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/AsistenciaDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/ImportacionDtos.cs`
- Create: `src/InfusionesLitoral.Application/DTOs/LiquidacionDtos.cs`
- Create: `src/InfusionesLitoral.Application/Services/AreaService.cs`
- Create: `src/InfusionesLitoral.Application/Services/RolService.cs`
- Create: `src/InfusionesLitoral.Application/Services/EmpleadoService.cs`
- Create: `src/InfusionesLitoral.Application/Services/ConceptoSalarialService.cs`
- Create: `src/InfusionesLitoral.Application/Services/FeriadoService.cs`
- Test: `tests/InfusionesLitoral.Tests/Application/AdministracionServicesTests.cs`

**Interfaces:**
- Consumes: Tasks 2 y 3 (`Domain`).
- Produces:
  - `Result` (`IsSuccess`, `Error`, `Success()`, `Failure(string)`) y `Result<T>` (`Value`, `Success(T)`, `Failure(string)`).
  - `TextNormalizer.Normalize(string? value)` (Trim, colapsa espacios, remueve diacríticos, `ToUpperInvariant()`).
  - `IUnitOfWork`: propiedades de acceso a los 7 repositorios (`Areas`, `Roles`, `Empleados`, `ConceptosSalariales`, `Asistencias`, `Feriados`, `Liquidaciones`), `Task<int> SaveChangesAsync(CancellationToken ct = default)`, `Task BeginTransactionAsync(CancellationToken ct = default)`, `Task CommitTransactionAsync(CancellationToken ct = default)`, `Task RollbackTransactionAsync(CancellationToken ct = default)`.
  - `IExcelImportReader`: `ExcelImportData LeerArchivo(string rutaArchivo, bool leerEmpleados, bool leerAsistencias)` retornando filas crudas tipadas/normalizadas con `NumeroFila` y lista de errores de lectura.
  - Servicios con interfaces `IAreaService`, `IRolService`, `IEmpleadoService`, `IConceptoSalarialService`, `IFeriadoService`:
    - `IAreaService`: `ListarAsync(bool soloActivas = false)`, `CrearAsync(CrearAreaDto)`, `ActualizarAsync(ActualizarAreaDto)`, `CambiarEstadoAsync(int id, bool activo)`.
    - `IRolService`: `ListarPorAreaAsync(int? areaId, bool soloActivos = false)`, `CrearAsync(CrearRolDto)`, `ActualizarAsync(ActualizarRolDto)`, `CambiarEstadoAsync(int id, bool activo)`.
    - `IEmpleadoService`: `ListarAsync(int? areaId = null, string? busqueda = null, bool soloActivos = false)`, `ObtenerPorIdAsync(int id)`, `CrearAsync(CrearEmpleadoDto)`, `ActualizarAsync(ActualizarEmpleadoDto)`, `CambiarEstadoAsync(int id, bool activo)`, `AsignarConceptosAsync(int empleadoId, IEnumerable<int> conceptoIds)`.
    - `IConceptoSalarialService`: `ListarAsync(bool soloActivos = false)`, `ListarNoGlobalesActivosAsync()`, `CrearAsync(CrearConceptoDto)`, `ActualizarAsync(ActualizarConceptoDto)`, `CambiarEstadoAsync(int id, bool activo)`.
    - `IFeriadoService`: `ListarPorAnioAsync(int? anio = null)`, `CrearAsync(CrearFeriadoDto)`, `EliminarAsync(int id)`.

- [ ] **Step 1: Escribir tests unitarios fallando en `tests/InfusionesLitoral.Tests/Application/AdministracionServicesTests.cs`**

Usar fakes livianos en memoria para `IUnitOfWork` y repositorios, cubriendo especialmente el punto 2 de **Review Focus**:
- `AreaService_NombreDuplicadoCaseInsensitive_DevuelveFailure`
- `ReviewFocus_AreaService_DesactivarConRolesActivosOEmpleadosActivos_DevuelveFailure`
- `RolService_MismoNombreEnDistintaArea_PermiteCrear_YMismoNombreEnMismaArea_DevuelveFailure`
- `ReviewFocus_RolService_DesactivarOCambiarAreaConEmpleadosActivos_DevuelveFailure`
- `EmpleadoService_CrearConRolDeOtraArea_DevuelveFailure`
- `EmpleadoService_LegajoODniDuplicado_DevuelveFailure`
- `EmpleadoService_SueldoBaseEnDtoProvieneAutomaticamenteDelRol`
- `EmpleadoService_AsignarConceptos_SoloPermiteConceptosNoGlobalesActivos`
- `ConceptoService_NombreDuplicadoOPorcentajeFueraDeRango_DevuelveFailure`
- `FeriadoService_FechaDuplicada_DevuelveFailure`

- [ ] **Step 2: Ejecutar tests para confirmar fallo inicial**

Run: `dotnet test --filter AdministracionServicesTests`
Expected: FAIL de compilación (servicios/interfaces no existen aún).

- [ ] **Step 3: Implementar `Result`, `TextNormalizer`, puertos, DTOs y los 5 servicios ABM en `src/InfusionesLitoral.Application/`**

Capturar `DomainException` en los servicios de aplicación y traducirlas a `Result.Failure(ex.Message)` para que la UI reciba siempre errores controlados. Asegurar que `AreaService`, `RolService`, `EmpleadoService`, `ConceptoSalarialService` y `FeriadoService` validen duplicados y reglas referenciales antes de `SaveChangesAsync`.

- [ ] **Step 4: Ejecutar tests y confirmar que pasan**

Run: `dotnet test --filter AdministracionServicesTests`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/InfusionesLitoral.Application/ tests/InfusionesLitoral.Tests/Application/AdministracionServicesTests.cs
git commit -m "feat(application): add Result pattern, ports, DTOs, and CRUD services"
```

---

### Task 5: Capa de Aplicación — `LiquidacionService` e `ImportacionExcelService`

**Files:**
- Create: `src/InfusionesLitoral.Application/Services/LiquidacionService.cs`
- Create: `src/InfusionesLitoral.Application/Services/ImportacionExcelService.cs`
- Test: `tests/InfusionesLitoral.Tests/Application/LiquidacionServiceTests.cs`
- Test: `tests/InfusionesLitoral.Tests/Application/ImportacionExcelServiceTests.cs`

**Interfaces:**
- Consumes: Tasks 3 y 4 (`MotorLiquidacion`, `IUnitOfWork`, `IExcelImportReader`, `TextNormalizer`, DTOs, `Result<T>`).
- Produces:
  - `ILiquidacionService`:
    - `Task<IReadOnlyList<EstadoEmpleadoPeriodoDto>> ObtenerEstadoPeriodoAsync(int anio, int mes)` (retorna empleados activos con `YaLiquidado` y cantidad de asistencias en ese mes).
    - `Task<Result<ResultadoLiquidacionLoteDto>> ProcesarLiquidacionAsync(ProcesarLiquidacionRequestDto request)` (`Anio`, `Mes`, `IReadOnlyList<int> EmpleadoIds`).
    - `Task<IReadOnlyList<LiquidacionResumenDto>> ListarLiquidacionesAsync(int? anio = null, int? mes = null, int? empleadoId = null)`.
    - `Task<Result<LiquidacionDetalleCompletoDto>> ObtenerDetalleAsync(int liquidacionId)`.
    - `Task<Result> AnularLiquidacionAsync(int liquidacionId)`.
  - `IImportacionExcelService`:
    - `Task<Result<ResultadoImportacionDto>> ImportarAsync(string rutaArchivo, bool importarEmpleados, bool importarAsistencias)`.
    - `Task<IReadOnlyList<AsistenciaListadoDto>> ListarAsistenciasAsync(int? anio = null, int? mes = null, int? empleadoId = null)`.

- [ ] **Step 1: Escribir tests unitarios fallando para ambos servicios**

En `LiquidacionServiceTests.cs` (cubriendo punto 4 de **Review Focus**):
- `ProcesarLiquidacion_LoteValido_IniciaYConfirmaTransaccion_YGuardaLiquidaciones`
- `ProcesarLiquidacion_EmpleadoYaLiquidadoEnPeriodo_DevuelveFailureSinGuardarNada`
- `ReviewFocus_ProcesarLiquidacion_ErrorAlGuardarSegundoEmpleado_EjecutaRollbackCompleto`
- `ProcesarLiquidacion_SinAsistenciasEnPeriodo_LiquidaYAgregaAdvertenciaEnResultado`
- `AnularLiquidacion_Existente_EliminaYPermiteReliquidar`

En `ImportacionExcelServiceTests.cs`:
- `Importar_EmpleadosYAsistencias_ProcesaEmpleadosPrimeroYLuegoAsistenciasEnTransaccion`
- `Importar_LegajoExistenteYAsistenciaDuplicada_OmiteSinErrorYCuentaOmitidos`
- `Importar_AreaORolInexistente_DniDuplicado_OLegajoDesconocido_ReportaNumeroDeFilaEImportaFilasValidas`
- `Importar_NingunaOpcionMarcada_DevuelveFailure`

- [ ] **Step 2: Ejecutar tests para verificar que fallan**

Run: `dotnet test --filter "LiquidacionServiceTests|ImportacionExcelServiceTests"`
Expected: FAIL.

- [ ] **Step 3: Implementar `LiquidacionService` e `ImportacionExcelService`**

- En `LiquidacionService.ProcesarLiquidacionAsync`: validar `anio`/`mes` y lista no vacía de `EmpleadoIds`; verificar existencia/estado activo y que ninguno tenga ya liquidación en `(Anio, Mes)` (`ExistsAsync`); cargar conceptos globales activos, feriados y asistencias del mes; abrir `BeginTransactionAsync()`, calcular con `MotorLiquidacion`, insertar todas las liquidaciones, `SaveChangesAsync()` y `CommitTransactionAsync()`; ante cualquier excepción ejecutar `RollbackTransactionAsync()` y relanzar/retornar error claro.
- En `ImportacionExcelService.ImportarAsync`: invocar `IExcelImportReader.LeerArchivo(...)`; abrir transacción en `IUnitOfWork`; si `importarEmpleados`, resolver `Area` y `Rol` vía `TextNormalizer.Normalize(...)` (recordando que `Rol` se busca dentro de esa `Area`), evitar duplicar `Legajo`/`DNI` (tanto en BD como dentro del mismo Excel) y guardar primero para obtener `Empleado.Id`; si `importarAsistencias`, buscar `Empleado` por `Legajo`, omitir duplicados `(EmpleadoId, Fecha)` (BD y dentro del mismo lote), validar `HoraSalida > HoraEntrada`, guardar y hacer `CommitTransactionAsync()`.

- [ ] **Step 4: Ejecutar tests y confirmar que pasan**

Run: `dotnet test --filter "LiquidacionServiceTests|ImportacionExcelServiceTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/InfusionesLitoral.Application/Services/ tests/InfusionesLitoral.Tests/Application/
git commit -m "feat(application): implement transactional payroll and Excel import services"
```

---

### Task 6: Infraestructura — EF Core SQL Server, Fluent API, Repositorios, `UnitOfWork`, `DataSeeder` y Migración Inicial

**Files:**
- Create: `src/InfusionesLitoral.Infrastructure/Persistence/AppDbContext.cs`
- Create: `src/InfusionesLitoral.Infrastructure/Persistence/DesignTimeDbContextFactory.cs`
- Create: `src/InfusionesLitoral.Infrastructure/Persistence/UnitOfWork.cs`
- Create: `src/InfusionesLitoral.Infrastructure/Persistence/DataSeeder.cs`
- Create: `src/InfusionesLitoral.Infrastructure/Persistence/Configurations/*.cs` (9 archivos: una configuración por entidad)
- Create: `src/InfusionesLitoral.Infrastructure/Repositories/*.cs` (7 repositorios)
- Create: `src/InfusionesLitoral.Infrastructure/DependencyInjection.cs`
- Create: `src/InfusionesLitoral.Infrastructure/Persistence/Migrations/*InitialCreate*`
- Test: `tests/InfusionesLitoral.Tests/Infrastructure/PersistenceIntegrationTests.cs`

**Interfaces:**
- Consumes: Tasks 2, 3, 4 y 5 (`Domain`, `Application`).
- Produces:
  - `AppDbContext(DbContextOptions<AppDbContext> options)` con los 9 `DbSet<>`.
  - `DependencyInjection.AddInfrastructure(this IServiceCollection services, string connectionString)` y `AddApplicationServices(this IServiceCollection services)` (registra `AppDbContext` con `UseSqlServer`, `IUnitOfWork`, 7 repositorios, `IExcelImportReader` en Task 7, `DataSeeder`, estrategias `ICalculadora*`, `MotorLiquidacion` y todos los `I*Service`).
  - `DataSeeder.SeedAsync(AppDbContext db, CancellationToken ct = default)` idempotente con los valores exactos de la spec:
    - 5 áreas: `Producción`, `Administración`, `Logística`, `Mantenimiento`, `Control de calidad`.
    - 8 roles: Producción (`Operario` `$900.000`, `Supervisora` `$1.350.000`), Logística (`Operario` `$880.000`, `Supervisora` `$1.300.000`), Mantenimiento (`Técnico` `$1.100.000`), Administración (`Analista` `$1.150.000`), Control de calidad (`Inspectora` `$1.050.000`, `Supervisora` `$1.350.000`).
    - 5 conceptos: `Jubilación` (Deducción, Porcentaje, `11`, Global), `Obra Social` (Deducción, Porcentaje, `3`, Global), `Ley 19.032 (PAMI)` (Deducción, Porcentaje, `3`, Global), `Presentismo` (Adicional, Porcentaje, `8.33`, Global), `Viáticos` (Adicional, MontoFijo, `50000`, No Global).
    - Feriados nacionales 2026 de Argentina (incluyendo `2026-11-20` Día de la Soberanía Nacional).

- [ ] **Step 1: Escribir tests de integración relacional (SQLite in-memory) fallando en `tests/InfusionesLitoral.Tests/Infrastructure/PersistenceIntegrationTests.cs`**

Usar conexión SQLite in-memory con `PRAGMA foreign_keys = ON` + `EnsureCreatedAsync()`, probando los puntos 2 y 4 de **Review Focus**:
1. `DataSeeder_EjecutadoDosVeces_EsIdempotenteYCrea5Areas8Roles5ConceptosYFeriados2026`
2. `Rol_MismoNombreEnDistintasAreas_Persiste_YMismoNombreEnMismaArea_LanzaDbUpdateException`
3. `ReviewFocus_Empleado_FkCompuestaAreaRol_RechazaRolDeOtraAreaEnBaseDeDatos` (intentar insertar vía SQL/EF un empleado cuyo `(RolId, AreaId)` no coincida con `Roles(Id, AreaId)` lanza `DbUpdateException`/`SqliteException`).
4. `Liquidacion_IndiceUnicoEmpleadoAnioMes_RechazaDuplicadoEnBaseDeDatos`
5. `ReviewFocus_UnitOfWork_RollbackRevierteLiquidacionYDetallesParciales`
6. `ReviewFocus_EditarSueldoBaseDeRolYDesactivarConcepto_NoModificaLiquidacionHistoricaPersistida`

- [ ] **Step 2: Ejecutar tests para verificar que fallan**

Run: `dotnet test --filter PersistenceIntegrationTests`
Expected: FAIL.

- [ ] **Step 3: Implementar `AppDbContext`, las 9 configuraciones Fluent API, los 7 repositorios, `UnitOfWork`, `DataSeeder`, `DesignTimeDbContextFactory` y `DependencyInjection`**

Detalles críticos de Fluent API:
- `RolConfiguration`: `HasIndex(r => new { r.AreaId, r.Nombre }).IsUnique()`; `HasAlternateKey(r => new { r.Id, r.AreaId })`; `Property(r => r.SueldoBase).HasPrecision(18, 2)`.
- `EmpleadoConfiguration`: `HasIndex(e => e.Legajo).IsUnique()`; `HasIndex(e => e.Dni).IsUnique()`; FK compuesta `HasOne(e => e.Rol).WithMany().HasForeignKey(e => new { e.RolId, e.AreaId }).HasPrincipalKey(r => new { r.Id, r.AreaId }).OnDelete(DeleteBehavior.Restrict)` y FK a `Area` con `DeleteBehavior.Restrict` (nota SQL Server: evitar múltiples cascade paths usando `DeleteBehavior.Restrict` en todas las FKs de `Empleado` y `Rol`).
- `LiquidacionConfiguration`: `HasIndex(l => new { l.EmpleadoId, l.Anio, l.Mes }).IsUnique()`; `HasMany(l => l.Detalles).WithOne().HasForeignKey(d => d.LiquidacionId).OnDelete(DeleteBehavior.Cascade)`.
- `LiquidacionDetalleConfiguration`: `HasOne<ConceptoSalarial>().WithMany().HasForeignKey(d => d.ConceptoSalarialId).OnDelete(DeleteBehavior.SetNull)`.
- `AsistenciaConfiguration`: `HasIndex(a => new { a.EmpleadoId, a.Fecha }).IsUnique()`.
- `FeriadoConfiguration`: `HasIndex(f => f.Fecha).IsUnique()`.

- [ ] **Step 4: Generar la migración EF Core `InitialCreate` para SQL Server y ejecutar tests**

Instalar `dotnet-ef` local tool (`dotnet new tool-manifest && dotnet tool install dotnet-ef --version 10.*`) y ejecutar:
`dotnet ef migrations add InitialCreate --project src/InfusionesLitoral.Infrastructure --startup-project src/InfusionesLitoral.Infrastructure --output-dir Persistence/Migrations`
*(Nota: `DesignTimeDbContextFactory` permite generar la migración sin necesidad de conectar a SQL Server).*
Revisar la migración generada para confirmar que no tiene múltiples `ON DELETE CASCADE` en SQL Server y que incluye la AK/FK compuesta `(RolId, AreaId)` y todos los índices únicos.

Run: `dotnet test --filter PersistenceIntegrationTests`
Expected: PASS (todos los tests de persistencia e integridad relacional en verde).

- [ ] **Step 5: Commit**

```bash
git add .config/ src/InfusionesLitoral.Infrastructure/ tests/InfusionesLitoral.Tests/Infrastructure/PersistenceIntegrationTests.cs
git commit -m "feat(infrastructure): add EF Core SQL Server schema, repositories, UoW, seeder, and initial migration"
```

---

### Task 7: Infraestructura — Lector Excel `ClosedXML` e Integración End-to-End con `Registros.xlsx`

**Files:**
- Create: `src/InfusionesLitoral.Infrastructure/Excel/ClosedXmlExcelImportReader.cs`
- Modify: `src/InfusionesLitoral.Infrastructure/DependencyInjection.cs` (registrar `IExcelImportReader` → `ClosedXmlExcelImportReader`)
- Test: `tests/InfusionesLitoral.Tests/Infrastructure/ExcelRegistrosIntegrationTests.cs`

**Interfaces:**
- Consumes: Tasks 4, 5 y 6 (`IExcelImportReader`, `ImportacionExcelService`, `LiquidacionService`, `AppDbContext`, `DataSeeder`, archivo real `Registros.xlsx`).
- Produces: `ClosedXmlExcelImportReader : IExcelImportReader` completamente registrado en DI.

- [ ] **Step 1: Escribir tests de integración fallando en `tests/InfusionesLitoral.Tests/Infrastructure/ExcelRegistrosIntegrationTests.cs`**

Incluir pruebas sobre el archivo real `Registros.xlsx` y sobre archivos `.xlsx` sintéticos en memoria para cubrir el punto 1 de **Review Focus**:
1. `ImportarRegistrosXlsxReal_Importa12EmpleadosY28AsistenciasSinErrores`
2. `ReimportarRegistrosXlsxReal_EsIdempotente_Omitiendo12EmpleadosY28Asistencias`
3. `LiquidarNoviembre2026ConRegistrosXlsxReal_CalculaValoresExactosParaCasosClave`:
   - Verificar con los datos sembrados (`Operario Producción = $900.000`, `Supervisora Producción = $1.350.000`, globales Jubilación 11%, Obra Social 3%, Ley 19.032 3%, Presentismo 8.33%):
     - Legajo `1001` (Juan Pérez, Operario Producción, `$900.000`): 1 demora (`2026-11-03` `08:20` → `$3.000`), 5 hs extras 100% (`2026-11-07` `08:00–13:00` → `$45.000`), 0 hs 50%.
     - Legajo `1002` (María Gómez, Supervisora Producción, `$1.350.000`): 0 demoras (`08:10` no descuenta), 1 h extra 50% (`2026-11-03` `18:00` → `$10.125`).
     - Legajo `1007` (Diego Sánchez, Operario Producción, `$900.000`): 1 demora (`08:15` exacto → `$3.000`), 1 h extra 50% (`18:00` → `$6.750`).
     - Legajo `1011` (Federico Castro, Operario Producción, `$900.000`): 1 demora (`08:25` → `$3.000`), `0.5m` h extra 50% (`17:30` → `$3.375`).
   - Verificar luego que intentar liquidar noviembre 2026 por segunda vez devuelve `Failure`, y que tras anular el recibo de `1001` se puede volver a liquidar solo `1001`.
4. `ReviewFocus_ExcelConFechasYHorasComoTexto_EncabezadosSinTildes_YFilasVacias_ImportaSinErrores` (generar `.xlsx` temporal con `ClosedXML` usando `"Area"` sin tilde, `"02/11/2026"`, `"08:20"`, `"17:30"` y 3 filas vacías al final).
5. `ReviewFocus_ExcelSinHojaRequeridaOArchivoInexistente_DevuelveErrorControladoSinExcepcion`

- [ ] **Step 2: Ejecutar tests para verificar que fallan**

Run: `dotnet test --filter ExcelRegistrosIntegrationTests`
Expected: FAIL (`ClosedXmlExcelImportReader` no existe).

- [ ] **Step 3: Implementar `ClosedXmlExcelImportReader` y registrarlo en `DependencyInjection.cs`**

Detalles clave:
- Abrir con `new XLWorkbook(rutaArchivo)` (si no existe o está corrupto, devolver error limpio en `ExcelImportData`).
- Resolver hojas comparando `TextNormalizer.Normalize(ws.Name)` contra `"EMPLEADOS"` e `"INGRESO"`.
- Mapear índices de columnas por encabezado normalizado (`"LEGAJO"`, `"DNI"`, `"NOMBRE"`, `"APELLIDO"`, `"FECHA DE INGRESO"`, `"AREA"`, `"ROL"` y `"FECHA"`, `"LEGAJO"`, `"HORA DE ENTRADA"`, `"HORA DE SALIDA"`), reportando columnas faltantes sin lanzar `NullReferenceException`.
- Omitir filas completamente vacías.
- Parsear fechas soportando `DateTime`, número serial Excel (`DateTime.FromOADate`) y texto (`dd/MM/yyyy`, `yyyy-MM-dd`, `InvariantCulture`/`es-AR`); parsear horas soportando `TimeSpan`, `DateTime` (fracción de día), `double` (`TimeSpan.FromDays(v)` redondeado al segundo) y texto (`HH:mm`, `HH:mm:ss`).

- [ ] **Step 4: Ejecutar tests y confirmar que pasan**

Run: `dotnet test --filter ExcelRegistrosIntegrationTests`
Expected: PASS (incluyendo verificación completa sobre el archivo real `Registros.xlsx`).

- [ ] **Step 5: Commit**

```bash
git add src/InfusionesLitoral.Infrastructure/Excel/ src/InfusionesLitoral.Infrastructure/DependencyInjection.cs tests/InfusionesLitoral.Tests/Infrastructure/ExcelRegistrosIntegrationTests.cs
git commit -m "feat(infrastructure): implement ClosedXML Excel reader and verify against Registros.xlsx"
```

---

### Task 8: Capa WinForms — Composition Root, Shell, Navegación y Vistas de Administración (ABM)

**Files:**
- Create: `src/InfusionesLitoral.WinForms/appsettings.json`
- Modify: `src/InfusionesLitoral.WinForms/Program.cs`
- Create: `src/InfusionesLitoral.WinForms/Navigation/IViewFactory.cs`
- Create: `src/InfusionesLitoral.WinForms/Navigation/ViewFactory.cs`
- Create: `src/InfusionesLitoral.WinForms/Navigation/UiTheme.cs`
- Create: `src/InfusionesLitoral.WinForms/MainForm.cs`
- Create: `src/InfusionesLitoral.WinForms/Views/AreasRolesView.cs`
- Create: `src/InfusionesLitoral.WinForms/Views/EmpleadosView.cs`
- Create: `src/InfusionesLitoral.WinForms/Views/ConceptosView.cs`
- Create: `src/InfusionesLitoral.WinForms/Views/FeriadosView.cs`
- Test: `tests/InfusionesLitoral.Tests/WinForms/DependencyInjectionGraphTests.cs`

**Interfaces:**
- Consumes: Tasks 4, 5, 6 y 7 (`I*Service`, DTOs, `AddInfrastructure`, `AddApplicationServices`, `AppDbContext`, `DataSeeder`).
- Produces:
  - `appsettings.json` copiado al output (`CopyToOutputDirectory=PreserveNewest`) con `ConnectionStrings:DefaultConnection`.
  - `IViewFactory`: `UserControl CrearVista<TView>() where TView : UserControl` (inyectando `IServiceScopeFactory` en las vistas para que cada operación async abra un scope limpio de `DbContext`, evitando concurrencia sobre un mismo `DbContext`).
  - `MainForm` con menú lateral y panel de contenido: en esta tarea cablea las 4 vistas de administración (`AreasRolesView`, `EmpleadosView`, `ConceptosView`, `FeriadosView`) para compilar 100% autónomamente; Task 9 agrega y conecta los 3 botones operativos (`Importar Excel`, `Liquidación Mensual`, `Recibos y Sueldos Netos`).
  - 4 vistas de administración funcionales (`AreasRolesView`, `EmpleadosView`, `ConceptosView`, `FeriadosView`).

- [ ] **Step 1: Escribir test de grafo de DI fallando en `tests/InfusionesLitoral.Tests/WinForms/DependencyInjectionGraphTests.cs`**

Verificar con `ValidateScopes = true` y `ValidateOnBuild = true` que `AddInfrastructure` + `AddApplicationServices` registran y resuelven correctamente los 7 servicios de aplicación (`IAreaService`, `IRolService`, `IEmpleadoService`, `IConceptoSalarialService`, `IFeriadoService`, `IImportacionExcelService`, `ILiquidacionService`), `MotorLiquidacion`, `IUnitOfWork` y `IExcelImportReader` dentro de un scope sin dependencias faltantes ni fugas de lifetime.

- [ ] **Step 2: Ejecutar test para verificar estado inicial**

Run: `dotnet test --filter DependencyInjectionGraphTests`
Expected: FAIL si falta algún registro o método `AddApplicationServices` / validación de scopes.

- [ ] **Step 3: Implementar `appsettings.json`, `Program.cs`, `IViewFactory`/`ViewFactory`, `UiTheme`, `MainForm` y las 4 vistas ABM**

Detalles obligatorios en las vistas:
- `Program.cs`: lee `appsettings.json`, arma `ServiceProvider` con `ValidateScopes = true`, ejecuta en bloque `try/catch` `await db.Database.MigrateAsync()` y `await DataSeeder.SeedAsync(db)` (si falla SQL Server, muestra `MessageBox` explicativo con la cadena configurada y sale limpiamente), luego `Application.Run(provider.GetRequiredService<MainForm>())`.
- `AreasRolesView`: SplitContainer maestro-detalle (izquierda: grilla + ABM Áreas; derecha: grilla + ABM Roles del área seleccionada con `NumericUpDown` para `SueldoBase` y activar/desactivar).
- `EmpleadosView`: filtros por Área y texto + grilla de empleados + formulario lateral/panel ABM con combo en cascada `Área -> Rol` (al cambiar Área recarga solo los roles activos de esa área y actualiza automáticamente un `TextBox` solo lectura con el `SueldoBase` del rol) + `CheckedListBox` para asignar conceptos no globales al empleado seleccionado.
- `ConceptosView`: grilla + ABM con `Nombre`, `Tipo` (`Adicional`/`Deducción`), `TipoCalculo` (`Monto Fijo`/`Porcentaje`), `Valor`, `CheckBox EsGlobal` y botón Activar/Desactivar.
- `FeriadosView`: selector de año + grilla de feriados + `DateTimePicker` + `Descripción` para alta y botón eliminar.
- Todas las llamadas a servicios usan `async/await`, abren un scope vía `IServiceScopeFactory`, manejan `Result.IsSuccess` mostrando `MessageBox` amigable ante errores y nunca referencian `AppDbContext` ni EF Core desde ninguna vista.

- [ ] **Step 4: Verificar compilación cruzada completa y tests**

Run: `dotnet build InfusionesLitoral.sln && dotnet test InfusionesLitoral.sln`
Expected: Build succeeded (0 errores, 0 warnings críticos en los 5 proyectos) y todos los tests PASS.

- [ ] **Step 5: Commit**

```bash
git add src/InfusionesLitoral.WinForms/ tests/InfusionesLitoral.Tests/WinForms/
git commit -m "feat(winforms): add DI shell, view factory, and admin views (areas, roles, employees, concepts, holidays)"
```

---

### Task 9: WinForms Vistas Operativas (Importación Excel, Liquidación, Recibos), `README.md` y Verificación Final

**Files:**
- Create: `src/InfusionesLitoral.WinForms/Views/ImportacionExcelView.cs`
- Create: `src/InfusionesLitoral.WinForms/Views/LiquidacionView.cs`
- Create: `src/InfusionesLitoral.WinForms/Views/RecibosView.cs`
- Modify: `src/InfusionesLitoral.WinForms/MainForm.cs` (conectar los 3 botones de navegación restantes)
- Modify: `src/InfusionesLitoral.WinForms/Program.cs` (registrar las 3 vistas en DI)
- Create: `README.md`

**Interfaces:**
- Consumes: Tasks 5, 7 y 8 (`IImportacionExcelService`, `ILiquidacionService`, `IEmpleadoService`, `IViewFactory`, `UiTheme`).
- Produces: aplicación completa con los 7 módulos WinForms integrados y documentación lista para defensa y entrega ZIP.

- [ ] **Step 1: Implementar `ImportacionExcelView`, `LiquidacionView` y `RecibosView` y conectarlas en `MainForm` y `Program.cs`**

Detalles obligatorios:
- `ImportacionExcelView`: botón "Seleccionar archivo Excel..." (`OpenFileDialog` filtro `*.xlsx`), checkboxes `Importar Empleados` y `Importar Asistencias (Ingreso)` (ambos tildados por defecto), botón "Importar", panel de resumen (empleados importados/omitidos, asistencias importadas/omitidas) + `ListBox` de advertencias/errores por fila, y grilla inferior de asistencias cargadas filtrable por Año/Mes y Empleado.
- `LiquidacionView`: selectores de `Año` (default `2026` o actual) y `Mes` (default `11` o actual), botón "Consultar período", grilla con `CheckBox` de selección, `Legajo`, `Empleado`, `Área`, `Rol`, `Sueldo Base`, `Asistencias en mes` y `Estado` (`Pendiente` / `Ya liquidado`), botones "Seleccionar pendientes" y "Procesar Liquidación", cartel de aviso si el período no tiene asistencias cargadas, y confirmación antes de ejecutar.
- `RecibosView`: filtros por `Año`, `Mes` y `Empleado`, grilla superior con los recibos del período (`Legajo`, `Empleado`, `Área`, `Rol`, `Sueldo Base`, `Adicionales`, `Horas Extras`, `Deducciones`, `Demoras`, `Sueldo Neto`) + etiqueta destacada con el **Total Neto a Pagar del período**; al seleccionar una fila, la grilla inferior muestra el detalle línea por línea (`Categoría`, `Descripción`, `Cantidad`, `Valor Unitario`, `Importe`), resaltando visualmente si algún sueldo neto resultara negativo; botón "Anular Liquidación" con diálogo de confirmación.

- [ ] **Step 2: Crear `README.md` en la raíz del repositorio**

Incluir de forma concisa:
- Descripción del proyecto (*Infusiones del Litoral S.A.* — Final DAS UAI).
- Diagrama de capas Clean Architecture y tabla de patrones de diseño aplicados (con ubicación exacta en el código para la defensa oral).
- Requisitos en Windows (Visual Studio 2026, .NET 10 SDK, SQL Server / LocalDB).
- Cómo configurar `src/InfusionesLitoral.WinForms/appsettings.json` si se usa SQL Server Express/Developer en lugar de `(localdb)\MSSQLLocalDB`.
- Flujo de prueba rápida paso a paso usando `Registros.xlsx` (importar → liquidar noviembre 2026 → consultar recibos y validar ejemplos del PDF).
- Cómo correr `dotnet test` y cómo armar `ApellidoNombreFinalDAS.zip` excluyendo `bin/`, `obj/` y `.vs/`.

- [ ] **Step 3: Verificación integral (Release build + todos los tests + chequeo de Clean Architecture)**

Run:
```bash
dotnet build InfusionesLitoral.sln -c Release
dotnet test InfusionesLitoral.sln -c Release --verbosity normal
```
Expected: 0 errores de compilación (incluyendo `InfusionesLitoral.WinForms`), 100% de tests unitarios, arquitectura e integración en verde. Verificar además con `grep` que ningún archivo dentro de `src/InfusionesLitoral.WinForms/Views/` importe `Microsoft.EntityFrameworkCore` ni `InfusionesLitoral.Infrastructure`.

- [ ] **Step 4: Commit final**

```bash
git add src/InfusionesLitoral.WinForms/ README.md
git commit -m "feat(winforms): add Excel import, payroll processing, receipts views and README"
```
