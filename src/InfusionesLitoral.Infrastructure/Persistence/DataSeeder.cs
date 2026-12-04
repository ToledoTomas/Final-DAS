using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InfusionesLitoral.Infrastructure.Persistence;

/// <summary>
/// Siembra los catálogos iniciales (áreas, roles, conceptos salariales y feriados 2026) únicamente cuando la base está vacía.
/// </summary>
public static class DataSeeder
{
    private static readonly string[] AreasIniciales =
    [
        "Producción",
        "Administración",
        "Logística",
        "Mantenimiento",
        "Control de calidad"
    ];

    private static readonly (string AreaNombre, string RolNombre, decimal SueldoBase)[] RolesIniciales =
    [
        ("Producción", "Operario", 900_000m),
        ("Producción", "Supervisora", 1_350_000m),
        ("Logística", "Operario", 880_000m),
        ("Logística", "Supervisora", 1_300_000m),
        ("Mantenimiento", "Técnico", 1_100_000m),
        ("Administración", "Analista", 1_150_000m),
        ("Control de calidad", "Inspectora", 1_050_000m),
        ("Control de calidad", "Supervisora", 1_350_000m)
    ];

    private static readonly (string Nombre, TipoConcepto Tipo, TipoCalculoConcepto TipoCalculo, decimal Valor, bool EsGlobal)[] ConceptosIniciales =
    [
        ("Jubilación", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 11m, true),
        ("Obra Social", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 3m, true),
        ("Ley 19.032 (PAMI)", TipoConcepto.Deduccion, TipoCalculoConcepto.Porcentaje, 3m, true),
        ("Presentismo", TipoConcepto.Adicional, TipoCalculoConcepto.Porcentaje, 8.33m, true),
        ("Viáticos", TipoConcepto.Adicional, TipoCalculoConcepto.MontoFijo, 50_000m, false)
    ];

    private static readonly (DateOnly Fecha, string Descripcion)[] Feriados2026 =
    [
        (new DateOnly(2026, 1, 1), "Año Nuevo"),
        (new DateOnly(2026, 3, 24), "Día Nacional de la Memoria por la Verdad y la Justicia"),
        (new DateOnly(2026, 4, 2), "Día del Veterano y de los Caídos en la Guerra de Malvinas"),
        (new DateOnly(2026, 5, 1), "Día del Trabajador"),
        (new DateOnly(2026, 5, 25), "Día de la Revolución de Mayo"),
        (new DateOnly(2026, 6, 20), "Paso a la Inmortalidad del Gral. Manuel Belgrano"),
        (new DateOnly(2026, 7, 9), "Día de la Independencia"),
        (new DateOnly(2026, 8, 17), "Paso a la Inmortalidad del Gral. José de San Martín"),
        (new DateOnly(2026, 10, 12), "Día del Respeto a la Diversidad Cultural"),
        (new DateOnly(2026, 11, 20), "Día de la Soberanía Nacional"),
        (new DateOnly(2026, 12, 8), "Inmaculada Concepción de María"),
        (new DateOnly(2026, 12, 25), "Navidad")
    ];

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        if (await db.Areas.AnyAsync(ct)
            || await db.Roles.AnyAsync(ct)
            || await db.ConceptosSalariales.AnyAsync(ct)
            || await db.Feriados.AnyAsync(ct))
        {
            return;
        }

        if (db.Database.CurrentTransaction is null && db.Database.IsRelational())
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                await SeedInicialAsync(db, ct);
                await transaction.CommitAsync(ct);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }

            return;
        }

        await SeedInicialAsync(db, ct);
    }

    private static async Task SeedInicialAsync(AppDbContext db, CancellationToken ct)
    {
        await SeedAreasAsync(db, ct);
        await SeedRolesAsync(db, ct);
        await SeedConceptosAsync(db, ct);
        await SeedFeriadosAsync(db, ct);
    }

    private static async Task SeedAreasAsync(AppDbContext db, CancellationToken ct)
    {
        var existentes = await db.Areas
            .Select(a => a.Nombre)
            .ToListAsync(ct);
        var nombresExistentes = existentes
            .Select(n => n.Trim().ToLowerInvariant())
            .ToHashSet();

        bool agregado = false;
        foreach (var nombre in AreasIniciales)
        {
            if (nombresExistentes.Add(nombre.Trim().ToLowerInvariant()))
            {
                await db.Areas.AddAsync(new Area(nombre), ct);
                agregado = true;
            }
        }

        if (agregado)
            await db.SaveChangesAsync(ct);
    }

    private static async Task SeedRolesAsync(AppDbContext db, CancellationToken ct)
    {
        var areas = await db.Areas.ToListAsync(ct);
        var areasPorNombre = areas.ToDictionary(
            a => a.Nombre.Trim().ToLowerInvariant(),
            a => a);

        var rolesExistentes = await db.Roles
            .Select(r => new { r.AreaId, r.Nombre })
            .ToListAsync(ct);
        var clavesExistentes = rolesExistentes
            .Select(r => (r.AreaId, Nombre: r.Nombre.Trim().ToLowerInvariant()))
            .ToHashSet();

        bool agregado = false;
        foreach (var (areaNombre, rolNombre, sueldoBase) in RolesIniciales)
        {
            if (!areasPorNombre.TryGetValue(areaNombre.Trim().ToLowerInvariant(), out var area))
                continue;

            var clave = (area.Id, rolNombre.Trim().ToLowerInvariant());
            if (clavesExistentes.Add(clave))
            {
                await db.Roles.AddAsync(new Rol(rolNombre, area, sueldoBase), ct);
                agregado = true;
            }
        }

        if (agregado)
            await db.SaveChangesAsync(ct);
    }

    private static async Task SeedConceptosAsync(AppDbContext db, CancellationToken ct)
    {
        var existentes = await db.ConceptosSalariales
            .Select(c => c.Nombre)
            .ToListAsync(ct);
        var nombresExistentes = existentes
            .Select(n => n.Trim().ToLowerInvariant())
            .ToHashSet();

        bool agregado = false;
        foreach (var (nombre, tipo, tipoCalculo, valor, esGlobal) in ConceptosIniciales)
        {
            if (nombresExistentes.Add(nombre.Trim().ToLowerInvariant()))
            {
                await db.ConceptosSalariales.AddAsync(
                    new ConceptoSalarial(nombre, tipo, tipoCalculo, valor, esGlobal),
                    ct);
                agregado = true;
            }
        }

        if (agregado)
            await db.SaveChangesAsync(ct);
    }

    private static async Task SeedFeriadosAsync(AppDbContext db, CancellationToken ct)
    {
        var fechasExistentes = (await db.Feriados
            .Select(f => f.Fecha)
            .ToListAsync(ct))
            .ToHashSet();

        bool agregado = false;
        foreach (var (fecha, descripcion) in Feriados2026)
        {
            if (fechasExistentes.Add(fecha))
            {
                await db.Feriados.AddAsync(new Feriado(fecha, descripcion), ct);
                agregado = true;
            }
        }

        if (agregado)
            await db.SaveChangesAsync(ct);
    }
}
