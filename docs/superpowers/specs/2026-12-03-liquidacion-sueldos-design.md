# Diseño del Sistema de Liquidación de Sueldos — Infusiones del Litoral S.A.

**Fecha:** 2026-12-03  
**Contexto:** Trabajo Final — Desarrollo y Arquitectura de Software (Ingeniería en Sistemas Informáticos, UAI)  
**Estado:** Aprobado

---

## 1. Intención y propósito

*Infusiones del Litoral S.A.* (empresa dedicada a la fabricación y comercialización de saquitos de té, café y yerba mate) gestiona actualmente sus empleados y registros de asistencia en planillas de Excel, lo que dificulta el cálculo confiable de haberes, adicionales, deducciones, demoras y horas extras.

El objetivo es construir desde cero una aplicación de escritorio en **.NET** que resuelva integralmente la administración organizacional, la importación de planillas Excel y la liquidación mensual de sueldos según [FINAL 2026 DAS.pdf](../../../FINAL%202026%20DAS.pdf) y el archivo real [Registros.xlsx](../../../Registros.xlsx). Además del cumplimiento funcional, la solución debe demostrar **Clean Architecture**, separación estricta de responsabilidades, patrones de diseño justificados por el problema, persistencia relacional transaccional y pruebas automatizadas, de modo que sea clara y sólida para su entrega (`ApellidoNombreFinalDAS.zip`) y defensa oral individual.

---

## 2. Objetivos, no-objetivos y anti-objetivos

### Objetivos (Goals)
- Cubrir los 9 requerimientos funcionales y las 9 consideraciones técnicas del enunciado.
- Importar sin preprocesamiento manual el archivo [Registros.xlsx](../../../Registros.xlsx) (hojas `Empleados` e `Ingreso`), manteniendo idempotencia ante re-importaciones.
- Ejecutar liquidaciones mensuales dentro de transacciones atómicas en SQL Server, impidiendo duplicaciones por `(Empleado, Año, Mes)` y conservando el detalle histórico inmutable de cada recibo.
- Aplicar Clean Architecture y patrones GoF con propósito real y trazabilidad directa para una defensa oral.
- Verificar automáticamente las reglas de negocio y el flujo de liquidación/importación con pruebas unitarias e integración (incluyendo todos los casos borde del PDF y de `Registros.xlsx`).
- Compilar y testear en entorno Linux durante el desarrollo, abriendo y ejecutando sin fricción en Windows con Visual Studio 2026 + SQL Server.

### No-objetivos (Non-goals)
- Autenticación, login o gestión de usuarios/permisos (la consigna no los requiere).
- Generación de recibos firmados digitalmente, exportación a PDF o integraciones externas (AFIP, bancos). *(Decisión propuesta: la consulta en pantalla del recibo y sus totales cubre la consigna).*
- Gestión de licencias, vacaciones, aguinaldo (SAC), descuentos por ausencias de día completo o turnos nocturnos que cruzan la medianoche.

### Anti-objetivos (Anti-goals)
- Lógica de cálculo, validaciones de negocio o acceso directo a EF Core / SQL dentro de los formularios WinForms.
- Dependencias desde `Domain` o `Application` hacia Entity Framework Core, SQL Server, ClosedXML o WinForms.
- Sobre-ingeniería artificial (CQRS/MediatR, capas vacías o patrones sin problema real que resolver).
- Alteración retroactiva de liquidaciones históricas al modificar el sueldo base de un rol o un concepto salarial.
- Dependencia de Microsoft Excel instalado (prohibido usar Office COM Interop).

---

## 3. Restricciones técnicas y de entorno

- **Versión de .NET:** `.NET 10` (`net10.0` para librerías/tests y `net10.0-windows` con `<EnableWindowsTargeting>true</EnableWindowsTargeting>` para el proyecto WinForms), versión LTS actual con soporte oficial en **Visual Studio 2026**. *(Migrado desde .NET 10 porque el entorno de ejecución solo dispone del runtime .NET 10).*
- **Proyecto de inicio:** Windows Forms (`InfusionesLitoral.WinForms`), exigido explícitamente por la consigna.
- **Base de datos relacional y ORM:** SQL Server + Entity Framework Core 10 (Code-First con migraciones). *(Decisión acordada con el usuario).*
  - *(Decisión propuesta)* Cadena de conexión en `appsettings.json`, apuntando por defecto a `Server=(localdb)\MSSQLLocalDB;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;` (disponible de serie en Visual Studio) y editable sin recompilar para SQL Server Express/Developer.
- **Lectura de Excel:** `ClosedXML` (licencia MIT, sin dependencias nativas ni Excel instalado). *(Decisión propuesta).*
- **Entorno de desarrollo vs ejecución visual:** El desarrollo y las pruebas automatizadas corren en Linux (usando contenedor `.NET 10 SDK`, ya que el host no tiene `dotnet` instalado); la ejecución visual y defensa se realizan en una máquina Windows con Visual Studio 2026 y SQL Server.

---

## 4. Enfoques evaluados y enfoque elegido

Se evaluaron tres arquitecturas reales sobre `.NET 10 + WinForms + EF Core + SQL Server`:

1. **Clean Architecture pragmática (4 capas + Servicios de Aplicación + Patrones GoF + DI en WinForms) — *(Elegido por el usuario)***
   - `Domain` puro con entidades ricas y estrategias de cálculo; `Application` con servicios por caso de uso, puertos (`IUnitOfWork`, repositorios, `IExcelImportReader`) y Result Pattern; `Infrastructure` con EF Core/SQL Server, transacciones y ClosedXML; `WinForms` con DI y Factory de vistas; `Tests` con xUnit.
   - *Trade-off:* máximo equilibrio entre rigor arquitectónico y claridad en defensa oral; no aísla eventos de controles WinForms con tests unitarios, pero testea el 100% de reglas de negocio y casos de uso.

2. **Clean Architecture + MVP (Passive View) en WinForms — *(Descartado)***
   - Agrega `I*View` + `Presenter` por cada pantalla.
   - *Trade-off:* hace testeable la lógica de presentación de WinForms, pero casi duplica la cantidad de archivos y ceremonia en UI, volviendo más engorroso recorrer flujos en la defensa.

3. **Clean Architecture + CQRS liviano (Commands/Queries + Handlers + FluentValidation) — *(Descartado)***
   - Separa cada operación en Command/Query + Handler + pipeline.
   - *Trade-off:* aporta separación estricta en sistemas grandes/APIs web, pero agrega indirección excesiva para una app de escritorio WinForms de este tamaño.

---

## 5. Modelo de dominio y reglas de negocio

### 5.1 Entidades e invariantes

#### `Area`
- `Id` (`int`, PK), `Nombre` (`string`, requerido, máx. 100, único case-insensitive), `Activo` (`bool`, default `true`).
- **Invariantes:** no puede darse de baja (`Activo = false`) si tiene roles activos o empleados activos asociados.
- **Seed inicial *(decisión propuesta)*:** las 5 áreas de la consigna (`Producción`, `Administración`, `Logística`, `Mantenimiento`, `Control de calidad`).

#### `Rol`
- `Id` (`int`, PK), `Nombre` (`string`, requerido, máx. 100), `AreaId` (`int`, FK → `Area`), `SueldoBase` (`decimal(18,2)`, `> 0`), `Activo` (`bool`, default `true`).
- **Unicidad:** índice único compuesto `(AreaId, Nombre)`. En [Registros.xlsx](../../../Registros.xlsx) existen roles homónimos en distintas áreas (`Operario` en Producción y Logística; `Supervisora` en Producción, Logística y Control de calidad), y la consigna indica que cada rol pertenece a una única área con su propio sueldo base.
- **Invariantes:**
  - `SueldoBase > 0`.
  - No puede darse de baja si tiene empleados activos asignados.
  - No puede cambiarse de `AreaId` si tiene empleados asignados (evita inconsistencia Área–Rol).
- **Seed inicial *(decisión propuesta)*:** los 8 roles presentes en `Registros.xlsx` para permitir importar el archivo de inmediato (todos editables desde la UI):
  - Producción: `Operario` ($900.000 — coincide con el ejemplo numérico del PDF), `Supervisora` ($1.350.000).
  - Logística: `Operario` ($880.000), `Supervisora` ($1.300.000).
  - Mantenimiento: `Técnico` ($1.100.000).
  - Administración: `Analista` ($1.150.000).
  - Control de calidad: `Inspectora` ($1.050.000), `Supervisora` ($1.350.000).

#### `Empleado`
- `Id` (`int`, PK), `Legajo` (`int`, `> 0`, único), `Dni` (`string`, 7–9 dígitos numéricos, único), `Nombre` (`string`, requerido, máx. 100), `Apellido` (`string`, requerido, máx. 100), `FechaIngreso` (`DateOnly`, requerido, `<= hoy`), `AreaId` (`int`, FK → `Area`), `RolId` (`int`, FK → `Rol`), `Activo` (`bool`, default `true`).
- **Sueldo base:** no existe columna manual de sueldo en `Empleado`; se obtiene siempre de `Rol.SueldoBase`.
- **Integridad Área–Rol (doble barrera):**
  1. En dominio: `Empleado` solo acepta un `Rol` cuyo `Rol.AreaId == Area.Id` (lanza `DomainException` si no coincide).
  2. En SQL Server *(decisión propuesta)*: clave alternativa única `(Id, AreaId)` en `Roles` + FK compuesta `(RolId, AreaId)` desde `Empleados` hacia `Roles(Id, AreaId)`, garantizando la regla también a nivel relacional.
- **Baja lógica:** dar de baja marca `Activo = false`, conservando asistencias y liquidaciones históricas.

#### `ConceptoSalarial` *(modelo flexible elegido por el usuario)*
- `Id` (`int`, PK), `Nombre` (`string`, requerido, máx. 120, único), `Tipo` (`Adicional` | `Deduccion`), `TipoCalculo` (`MontoFijo` | `Porcentaje`), `Valor` (`decimal(18,2)`), `EsGlobal` (`bool`), `Activo` (`bool`, default `true`).
- **Invariantes:** `Valor > 0`; si `TipoCalculo == Porcentaje`, además `Valor <= 100`.
- **Alcance:**
  - `EsGlobal == true`: aplica automáticamente a todos los empleados activos al liquidar.
  - `EsGlobal == false`: aplica solo a los empleados a los que esté asignado mediante `EmpleadoConcepto`.
- **Seed inicial *(decisión propuesta)*:**
  - `Jubilación` (Deducción, Porcentaje, `11%`, Global, Activo).
  - `Obra Social` (Deducción, Porcentaje, `3%`, Global, Activo).
  - `Ley 19.032 (PAMI)` (Deducción, Porcentaje, `3%`, Global, Activo).
  - `Presentismo` (Adicional, Porcentaje, `8.33%`, Global, Activo).
  - `Viáticos` (Adicional, Monto fijo, `$50.000`, No global, Activo — útil para demostrar asignación individual en la defensa).

#### `EmpleadoConcepto`
- Tabla de relación con PK compuesta `(EmpleadoId, ConceptoSalarialId)`.
- Permite asignar conceptos con `EsGlobal == false` a empleados puntuales. Si un concepto pasa a ser `EsGlobal == true` o `Activo == false`, la liquidación deduplica por `ConceptoSalarial.Id` y nunca aplica el mismo concepto dos veces.

#### `Asistencia`
- `Id` (`int`, PK), `EmpleadoId` (`int`, FK → `Empleado`), `Fecha` (`DateOnly`), `HoraEntrada` (`TimeOnly`), `HoraSalida` (`TimeOnly`).
- **Unicidad:** índice único `(EmpleadoId, Fecha)`.
- **Invariante:** `HoraSalida > HoraEntrada`.

#### `Feriado` *(decisión propuesta confirmada)*
- `Id` (`int`, PK), `Fecha` (`DateOnly`, único), `Descripcion` (`string`, requerido, máx. 150).
- **Seed inicial *(decisión propuesta)*:** feriados nacionales fijos/principales de Argentina 2026 (incluyendo `2026-11-20` Día de la Soberanía Nacional dentro del mes de ejemplo del Excel), todos administrables vía ABM simple.

#### `Liquidacion` y `LiquidacionDetalle` (snapshot histórico inmutable)
- **`Liquidacion`:**
  - `Id` (`int`, PK), `EmpleadoId` (`int`, FK → `Empleado`), `Anio` (`int`, 2000–2100), `Mes` (`int`, 1–12), `FechaLiquidacion` (`DateTime`).
  - Snapshots de cabecera: `AreaNombre`, `RolNombre`, `SueldoBase` (`decimal(18,2)`).
  - Totales congelados: `TotalAdicionales`, `TotalHorasExtras`, `TotalDeducciones`, `TotalDescuentosDemoras`, `SueldoNeto` (`decimal(18,2)`).
  - **Unicidad:** índice único `(EmpleadoId, Anio, Mes)` — impide duplicar liquidaciones por empleado y período tanto en negocio como en BD.
- **`LiquidacionDetalle`:**
  - `Id` (`int`, PK), `LiquidacionId` (`int`, FK → `Liquidacion`, borrado en cascada al anular liquidación), `Descripcion` (`string`), `Categoria` (`SueldoBase` | `Adicional` | `HorasExtras50` | `HorasExtras100` | `Deduccion` | `DescuentoDemora`), `Cantidad` (`decimal(10,2)?`), `ValorUnitario` (`decimal(18,2)?`), `Importe` (`decimal(18,2)` siempre `>= 0`), `ConceptoSalarialId` (`int?`, FK opcional con `SetNull`).

---

### 5.2 Reglas exactas de cálculo de liquidación

Todas las cifras monetarias de cada línea se redondean con `Math.Round(valor, 2, MidpointRounding.AwayFromZero)` *(decisión propuesta)*.

1. **Sueldo base:** tomado de `empleado.Rol.SueldoBase`. Genera 1 línea `SueldoBase`.
2. **Adicionales y Deducciones:** se recopilan todos los `ConceptoSalarial` con `Activo == true` que sean `EsGlobal == true` o estén asignados al empleado (deduplicados por `Id`).
   - `MontoFijo` → `importe = concepto.Valor`.
   - `Porcentaje` → `importe = Round(sueldoBase * concepto.Valor / 100m, 2)` (base: `SueldoBase`).
   - Cada concepto aplicado genera su propia línea en `LiquidacionDetalle` (`Adicional` o `Deduccion`).
3. **Descuentos por demoras:**
   - Evalúa solo registros de `Asistencia` del período `(Anio, Mes)` en **días hábiles** (`Lunes` a `Viernes` que **no** figuren en `Feriados`).
   - Jornada laboral inicia a las `08:00`. Si `HoraEntrada >= 08:15` (demora `>= 15` minutos), cuenta como día con demora.
   - Descuento por día = `(sueldoBase / 30m) * 0.10m`.
   - Si `diasConDemora > 0`, se agrega 1 línea `DescuentoDemora` con `Cantidad = diasConDemora`, `ValorUnitario = Round((sueldoBase / 30m) * 0.10m, 2)` e `Importe = Round(diasConDemora * (sueldoBase / 30m) * 0.10m, 2)`.
   - *Verificación PDF:* `$900.000 / 30 = $30.000`, 10% = `$3.000`; 2 días = `$6.000`.
4. **Horas extras:**
   - Valor hora normal = `sueldoBase / 200m`.
   - Para cada `Asistencia` del período `(Anio, Mes)`:
     - **Sábado, domingo o feriado:** todas las horas trabajadas `(decimal)(HoraSalida - HoraEntrada).TotalHours` suman a `horasExtras100` (confirmado por los registros del sábado `2026-11-07` de `08:00` a `13:00/14:00/15:00` en `Registros.xlsx`). Tarifa: `valorHoraNormal * 2.0m`.
     - **Día hábil (lunes a viernes no feriado):** si `HoraSalida > 17:00`, las horas desde `max(HoraEntrada, 17:00)` hasta `HoraSalida` suman a `horasExtras50` con proporción exacta (ej. `17:30` = `0,50` hs). Tarifa: `valorHoraNormal * 1.5m`.
   - Un mismo día hábil puede generar simultáneamente demora y hora extra (caso real del legajo `1011` el `2026-11-03`: entrada `08:25`, salida `17:30`).
   - Si `horasExtras50 > 0`, se agrega 1 línea `HorasExtras50`; si `horasExtras100 > 0`, 1 línea `HorasExtras100`.
   - *Verificación PDF:* `$900.000 / 200 = $4.500`; 2 hs al 50% (`$6.750`) = `$13.500`.
5. **Sueldo neto:**
   $$\text{Sueldo neto} = \text{Sueldo base} + \text{TotalAdicionales} + \text{TotalHorasExtras} - \text{TotalDeducciones} - \text{TotalDescuentosDemoras}$$
   *(Decisión propuesta: se conserva el resultado exacto de la fórmula sin truncar a 0 para mantener consistencia contable; si resultara negativo, se marca visualmente en la UI).*
6. **Liquidación mensual, duplicados y transacciones:**
   - El usuario selecciona `(Año, Mes)` y liquida los empleados activos seleccionados (por defecto, todos los activos pendientes de ese período).
   - Se liquidan empleados activos tengan o no asistencias cargadas en el período *(decisión propuesta: si no tiene asistencias, demoras y horas extras valen $0, pero cobra sueldo base + conceptos; se advierte en pantalla si el período no tiene asistencias cargadas)*.
   - Si alguno de los empleados solicitados ya posee liquidación en `(Anio, Mes)`, se rechaza la operación con error claro (sin insertar nada).
   - Toda la operación del lote se ejecuta dentro de una única transacción (`IUnitOfWork.BeginTransactionAsync` / `CommitAsync` / `RollbackAsync`).
   - Se permite **anular/eliminar** una liquidación existente desde la consulta de recibos (con confirmación) para poder recalcular en pruebas o demostraciones.

---

### 5.3 Especificación de importación de Excel (`Registros.xlsx`)

El archivo real [Registros.xlsx](../../../Registros.xlsx) contiene dos hojas:
- **`Empleados`:** columnas `Legajo`, `DNI`, `Nombre`, `Apellido`, `Fecha de ingreso`, `Área`, `Rol`.
- **`Ingreso`:** columnas `Fecha`, `Legajo`, `Hora de entrada`, `Hora de salida`.

Reglas del servicio `ImportacionExcelService` *(decisión propuesta confirmada)*:
- El usuario elige un archivo `.xlsx` y marca si desea importar `Empleados`, `Ingreso` o ambas (cuando se eligen ambas, se procesa primero `Empleados` y luego `Ingreso`).
- Matching de nombres de hoja, encabezados, áreas y roles normalizado (ignora espacios sobrantes y diferencias de mayúsculas/minúsculas).
- **Hoja `Empleados`:**
  - Si ya existe un empleado con ese `Legajo` → se omite y cuenta en `EmpleadosOmitidos` (no sobrescribe).
  - Si `DNI` ya existe en otro empleado, o el `Área` / `Rol` (en esa área) no existen, o faltan datos obligatorios → se registra en la lista de errores con número de fila y no se inserta esa fila.
- **Hoja `Ingreso`:**
  - Valida existencia del `Legajo`, fecha válida y `HoraSalida > HoraEntrada`.
  - Si ya existe asistencia para `(EmpleadoId, Fecha)` → se omite y cuenta en `AsistenciasOmitidas` (idempotente).
  - Filas inválidas se reportan con número de fila sin abortar las filas válidas.
- Las inserciones válidas de cada importación se persisten dentro de una transacción en `IUnitOfWork` y se devuelve un `ResultadoImportacionDto` con totales y detalle de omitidos/errores.

---

## 6. Arquitectura, capas y patrones de diseño

### 6.1 Estructura de la solución (`InfusionesLitoral.sln`)

```text
InfusionesLitoral.sln
├── src/
│   ├── InfusionesLitoral.Domain/          # Entidades, enums, excepciones, reglas y estrategias de cálculo
│   ├── InfusionesLitoral.Application/     # Casos de uso (servicios), DTOs, puertos/interfaces, Result<T>
│   ├── InfusionesLitoral.Infrastructure/  # EF Core (SQL Server), Migraciones, Repositorios, UoW, ClosedXML, Seeder
│   └── InfusionesLitoral.WinForms/        # Proyecto de inicio: DI, FormFactory, MainForm y vistas (UserControls)
└── tests/
    └── InfusionesLitoral.Tests/           # Tests unitarios de dominio + integración de servicios y Excel
```

**Regla de dependencias:**
- `Domain` → *(cero dependencias NuGet ni de otros proyectos)*.
- `Application` → `Domain`.
- `Infrastructure` → `Application`, `Domain`, `Microsoft.EntityFrameworkCore.SqlServer`, `ClosedXML`.
- `WinForms` → `Application`, `Infrastructure` *(referenciada únicamente en el Composition Root `Program.cs` para registrar servicios; los formularios y controles dependen solo de interfaces de `Application`)*.
- `Tests` → `Domain`, `Application`, `Infrastructure` (+ `xUnit`, `Microsoft.EntityFrameworkCore.Sqlite` para tests de integración relacionales en memoria).

### 6.2 Patrones de diseño aplicados

| Patrón | Ubicación | Problema concreto que resuelve |
|---|---|---|
| **Clean Architecture / DIP** | Toda la solución | Desacopla el motor de liquidación de WinForms, EF Core, SQL Server y ClosedXML. |
| **Repository + Unit of Work** | `Application` (interfaces) + `Infrastructure` (EF Core) | Desacopla el acceso a datos y coordina transacciones atómicas en liquidación e importación. |
| **Strategy** | `Domain/Services` (`ICalculadoraConcepto`, `ICalculadoraHorasExtras`, `ICalculadoraDemoras`) | Encapsula reglas de cálculo intercambiables (fijo vs porcentaje; horas extras hábil 50% vs fin de semana/feriado 100%; demoras ≥15 min) facilitando extensión y testing aislado. |
| **Factory** | `WinForms/Navigation/IViewFactory` | Instancia vistas/controles con DI creando scopes aislados (`IServiceScopeFactory`) para que cada operación use un `DbContext` fresco sin conflictos de ciclo de vida en WinForms. |
| **Result Pattern** | `Application/Common/Result` | Transporta errores de validación y negocio hacia la UI de forma explícita y tipada sin usar excepciones como control de flujo. |

### 6.3 Inicialización de base de datos al iniciar la aplicación

*(Decisión propuesta)* Al arrancar `InfusionesLitoral.WinForms`:
1. Carga la cadena de conexión desde `appsettings.json`.
2. Ejecuta `Database.MigrateAsync()` para crear/actualizar automáticamente la base de datos en SQL Server.
3. Ejecuta `DataSeeder.SeedAsync()` de forma idempotente (siembra las 5 áreas, 8 roles del Excel, conceptos salariales base y feriados 2026 solo si la base está vacía).
4. Si SQL Server no está accesible, muestra un diálogo claro explicando cómo revisar la cadena de conexión en `appsettings.json` en lugar de cerrar con una excepción sin manejar.
5. Incluye `IDesignTimeDbContextFactory<AppDbContext>` en `Infrastructure` para soportar migraciones desde Visual Studio y CLI.

---

## 7. Interfaz de usuario (WinForms)

Shell principal (`MainForm`) con barra de navegación lateral y contenedor central de vistas (`UserControl`) con las siguientes secciones:

1. **Áreas y Roles:** vista maestro-detalle (izquierda: ABM de Áreas; derecha: ABM de Roles del área seleccionada con Sueldo Base).
2. **Empleados:** listado con búsqueda y filtro por área + ABM con combo en cascada `Área → Rol` (solo roles activos del área elegida) y `Sueldo Base` en solo lectura + sección para tildar/asignar conceptos no globales al empleado.
3. **Conceptos Salariales:** ABM de Adicionales y Deducciones (Tipo, Monto Fijo / Porcentaje, Valor, Global/Asignable, Activo).
4. **Feriados:** ABM simple de fechas feriadas filtrable por año.
5. **Importación Excel y Asistencias:** selector de archivo `.xlsx`, opciones de importación (`Empleados`, `Ingreso` o ambas), resumen de importados/omitidos/errores por fila y grilla de consulta de asistencias cargadas filtrable por período y empleado.
6. **Procesar Liquidación:** selector de `Año` y `Mes`, grilla de empleados activos con estado (`Pendiente` / `Ya liquidado`), selección de empleados a liquidar y ejecución transaccional con resumen de resultado.
7. **Recibos y Sueldos Netos:** filtro por período `(Año, Mes)` y/o empleado, grilla con resumen de sueldo neto por empleado + total general a pagar del período, panel lateral/inferior con el detalle línea por línea del recibo seleccionado y botón para anular/eliminar liquidación con confirmación.

---

## 8. Estrategia de verificación y pruebas

- **Tests unitarios de `Domain`:**
  - Invariantes de `Area`, `Rol`, `Empleado` (rechazar rol de otra área, validar sueldo base `> 0`, DNI y legajo), `ConceptoSalarial` (porcentaje `> 100` o `<= 0`), `Asistencia` (`Salida <= Entrada`).
  - Cálculo exacto del ejemplo del PDF (`$900.000` → demora `$3.000`/`$6.000`, 2 hs extras hábil `$13.500`).
  - Casos borde de `Registros.xlsx`: entrada `07:55`, `08:05`, `08:10` (sin demora), `08:15` exacto (con demora), `08:18`, `08:20`, `08:25`; salidas `17:30` (0,5 h), `18:30` (1,5 h), `19:00` (2 h); sábado `08:00–13:00` (5 h al 100%); feriado en día de semana (todas las horas al 100% y sin demora); mismo día con demora + hora extra (legajo `1011`).
  - Conceptos fijos, porcentuales, globales, asignados por empleado, inactivos y no-duplicación si un concepto asignado pasa a global.
- **Tests de integración (`Application` + `Infrastructure`):**
  - Base de datos relacional real SQLite in-memory (verificando FKs, índice único `(AreaId, Nombre)`, índice único `(EmpleadoId, Anio, Mes)` y rollback transaccional ante fallo).
  - Importación real de [Registros.xlsx](../../../Registros.xlsx) (12 empleados + 28 asistencias) y re-importación idempotente (0 duplicados).
  - Liquidación completa de noviembre 2026 con los datos de `Registros.xlsx`, verificación de impedimento de duplicación para el mismo período, e inmutabilidad del recibo luego de modificar el sueldo base del rol.
- **Compilación cruzada:** `dotnet build` y `dotnet test` ejecutados sobre toda la solución (incluyendo `InfusionesLitoral.WinForms` con `EnableWindowsTargeting=true`) antes de dar por cerrada la implementación.

---

## 9. Qué queda a criterio del implementador

- Estética visual de WinForms (paleta de colores, tipografía, íconos, tamaños mínimos, orden de columnas y helpers de grilla).
- Nombres internos exactos de DTOs, comandos internos de UI y organización de subcarpetas menores dentro de cada capa.
- Generación del archivo inicial de migración EF Core (`InitialCreate`) compatible con SQL Server.
- Configuración del entorno de compilación en Linux (uso de contenedor `.NET 10 SDK` si `dotnet` no está en el host) para ejecutar `dotnet build` y `dotnet test`.
- `README.md` claro en la raíz con pasos para abrir en Visual Studio 2026, configurar `appsettings.json` si se usa SQL Server Express/Developer en lugar de LocalDB, y generar el ZIP de entrega `ApellidoNombreFinalDAS.zip`.
