# Infusiones del Litoral S.A. — Sistema de Liquidación de Sueldos

Aplicación de escritorio en **.NET 9 (Windows Forms)** desarrollada para el **Trabajo Final de Desarrollo y Arquitectura de Software (UAI)** sobre SQL Server, con **Clean Architecture**, persistencia transaccional vía **Entity Framework Core 9**, lectura de planillas Excel vía **ClosedXML** y suite completa de pruebas automatizadas con **xUnit**.

---

## Arquitectura (Clean Architecture)

```text
InfusionesLitoral.sln
├── src/
│   ├── InfusionesLitoral.Domain/          # Entidades ricas, invariantes, enums, MotorLiquidacion y estrategias
│   ├── InfusionesLitoral.Application/     # Casos de uso, DTOs, puertos (IUnitOfWork, repositorios, IExcelImportReader), Result<T>
│   ├── InfusionesLitoral.Infrastructure/  # EF Core 9 (SQL Server), migraciones, DataSeeder, UnitOfWork, ClosedXML
│   └── InfusionesLitoral.WinForms/        # Proyecto de inicio: Composition Root (Program.cs), MainForm, ViewFactory y 7 vistas
└── tests/
    └── InfusionesLitoral.Tests/           # Pruebas unitarias de dominio, servicios, arquitectura e integración con Registros.xlsx
```

**Regla de dependencias:**
- `Domain`: cero dependencias externas ni de otros proyectos.
- `Application`: depende únicamente de `Domain`.
- `Infrastructure`: implementa las interfaces de `Application` usando EF Core (`SqlServer`) y `ClosedXML`.
- `WinForms`: las vistas (`Views/`) y navegación (`Navigation/`, `MainForm.cs`) dependen solo de `Application` (`IServiceScopeFactory` + interfaces de servicios). Únicamente `Program.cs` referencia `Infrastructure` como *Composition Root*.

---

## Patrones de Diseño Aplicados (Referencia para Defensa)

| Patrón | Ubicación exacta | Problema que resuelve |
|---|---|---|
| **Clean Architecture / DIP** | `src/InfusionesLitoral.Application/Interfaces/` y `src/InfusionesLitoral.Infrastructure/` | Desacopla reglas salariales y casos de uso de SQL Server, ClosedXML y WinForms. |
| **Repository + Unit of Work** | `src/InfusionesLitoral.Application/Interfaces/IUnitOfWork.cs`, `src/InfusionesLitoral.Infrastructure/Persistence/UnitOfWork.cs`, `src/InfusionesLitoral.Infrastructure/Repositories/` | Coordina transacciones atómicas en importación y liquidación mensual evitando persistencias parciales. |
| **Strategy (+ Resolver)** | `src/InfusionesLitoral.Domain/Services/` (`ICalculadoraConcepto.cs`, `CalculadoraMontoFijoStrategy.cs`, `CalculadoraPorcentajeStrategy.cs`, `CalculadoraConceptoResolver.cs`, `ICalculadoraDemoras.cs`, `CalculadoraDemorasEstandar.cs`, `ICalculadoraHorasExtras.cs`, `CalculadoraHorasExtrasEstandar.cs`, `MotorLiquidacion.cs`) | Encapsula e intercambia reglas de cálculo (monto fijo vs. porcentaje, horas extras 50% en hábiles / 100% en fines de semana y feriados, demoras >= 15 min) sin modificar `MotorLiquidacion`. |
| **Factory + Scoped DI** | `src/InfusionesLitoral.WinForms/Navigation/IViewFactory.cs`, `src/InfusionesLitoral.WinForms/Navigation/ViewFactory.cs`, `src/InfusionesLitoral.WinForms/Program.cs`, `src/InfusionesLitoral.Infrastructure/Persistence/DesignTimeDbContextFactory.cs` | Instancia cada vista bajo demanda desde DI; cada operación en las vistas abre un `IServiceScope` fresco para aislar `AppDbContext`. |
| **Result Pattern** | `src/InfusionesLitoral.Application/Common/Result.cs` y `src/InfusionesLitoral.Application/Services/` | Propaga errores de negocio y validación hacia WinForms de forma explícita y tipada sin usar excepciones como control de flujo. |
| **Snapshot Inmutable** | `src/InfusionesLitoral.Domain/Entities/Liquidacion.cs` y `LiquidacionDetalle.cs` | Congela puesto, sueldo base y líneas de cada recibo emitido frente a futuros cambios en roles o conceptos. |

---

## Requisitos en Windows

- **Visual Studio 2022** versión **17.12 o superior** (con carga de trabajo *Desarrollo de escritorio de .NET*).
- **.NET 9 SDK** (`net9.0` / `net9.0-windows`).
- **SQL Server** (LocalDB incluido con Visual Studio 2022, SQL Server Express o SQL Server Developer).

---

## Configuración de SQL Server (`appsettings.json`)

Por defecto, `src/InfusionesLitoral.WinForms/appsettings.json` apunta a **LocalDB**:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

Si utiliza **SQL Server Express** o **SQL Server Developer**, ajuste `DefaultConnection` sin recompilar (o antes de compilar en `src/InfusionesLitoral.WinForms/appsettings.json`):

- **SQL Server Express:**
  `Server=.\SQLEXPRESS;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;`
- **SQL Server Developer / instancia por defecto:**
  `Server=localhost;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;`

Al iniciar `InfusionesLitoral.WinForms`, la aplicación ejecuta automáticamente `Database.MigrateAsync()` y `DataSeeder.SeedAsync()` (siembra de forma idempotente las 5 áreas, los 8 roles iniciales, 5 conceptos salariales base y los 12 feriados nacionales de 2026).

---

## Flujo de Prueba Rápida con `Registros.xlsx`

1. Abrir `InfusionesLitoral.sln` en Visual Studio 2022 (el proyecto de inicio predeterminado es `InfusionesLitoral.WinForms`) y ejecutar con **F5**.
2. **Importación Excel:** ir a **Importación Excel**, presionar **Seleccionar archivo Excel...**, elegir `Registros.xlsx` (raíz del repositorio) con ambas casillas marcadas y presionar **Importar**.
   - Resultado esperado: **12 empleados importados**, **28 asistencias importadas**, **0 errores** (si se vuelve a importar, omite los 12 empleados y 28 asistencias de forma idempotente).
3. **Liquidación de Noviembre 2026:** ir a **Liquidación de Sueldos**, verificar el período **Año: 2026** / **Mes: 11 - Noviembre** (seleccionado por defecto), revisar los empleados pendientes con sus asistencias y presionar **Procesar Liquidación**.
   - Resultado esperado: **12 liquidaciones emitidas**. Si se intenta volver a liquidar un empleado ya liquidado en ese período, aparece bloqueado/rechazado.
4. **Recibos y Validación de Cálculos:** ir a **Recibos y Netos** y seleccionar cada fila para inspeccionar su detalle línea por línea (valores verificados contra las reglas del enunciado):
   - **Legajo 1001 — Juan Pérez** (*Producción / Operario*, base `$ 900.000,00`): 1 demora (`2026-11-03 08:20`, `- $ 3.000,00`), 5 hs extras al 100% (`2026-11-07` sábado `08:00-13:00`, `+ $ 45.000,00`), adicionales `$ 74.970,00`, deducciones `$ 153.000,00` → **Sueldo Neto: `$ 863.970,00`**.
   - **Legajo 1002 — María Gómez** (*Producción / Supervisora*, base `$ 1.350.000,00`): 0 demoras (`08:10` dentro de tolerancia), 1 h extra al 50% (`$ 10.125,00`) → **Sueldo Neto: `$ 1.243.080,00`**.
   - **Legajo 1007 — Diego Sánchez** (*Producción / Operario*, base `$ 900.000,00`): 1 demora exacta (`08:15`, `- $ 3.000,00`), 1 h extra al 50% (`$ 6.750,00`) → **Sueldo Neto: `$ 825.720,00`**.
   - **Legajo 1011 — Federico Castro** (*Producción / Operario*, base `$ 900.000,00`): 1 demora (`08:25`, `- $ 3.000,00`) y 0,5 h extra al 50% el mismo día (`17:30`, `+ $ 3.375,00`) → **Sueldo Neto: `$ 822.345,00`**.
   - Opcionalmente, pruebe **Anular Liquidación** en un recibo para verificar que vuelve a figurar como *Pendiente* en **Liquidación de Sueldos**.

---

## Pruebas Automatizadas

Desde la raíz del repositorio:

```bash
dotnet test InfusionesLitoral.sln -c Release
```

Incluye tests unitarios de entidades e invariantes de dominio, reglas de `MotorLiquidacion`, validaciones de servicios de aplicación, cumplimiento de Clean Architecture, persistencia relacional e integración real sobre `Registros.xlsx`.

---

## Preparación del ZIP de Entrega (`ApellidoNombreFinalDAS.zip`)

Antes de comprimir la entrega, asegúrese de excluir las carpetas generadas de compilación e IDE:

- Excluir: `bin/`, `obj/`, `.vs/`, `TestResults/`, `.git/` y `.superpowers/`.
- Incluir: `InfusionesLitoral.sln`, `README.md`, `Registros.xlsx`, `src/` y `tests/`.

Ejemplo en PowerShell (Windows):

```powershell
# Limpiar bin/ y obj/ antes de comprimir
Get-ChildItem -Recurse -Directory -Include bin,obj,.vs,TestResults | Remove-Item -Recurse -Force

# Comprimir archivos del proyecto (sin .git ni .superpowers)
Compress-Archive -Path InfusionesLitoral.sln, README.md, Registros.xlsx, src, tests -DestinationPath ApellidoNombreFinalDAS.zip
```
