using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Services;
using InfusionesLitoral.Infrastructure;
using InfusionesLitoral.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.Tests.WinForms;

public class DependencyInjectionGraphTests
{
    private const string DummySqlServerConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=InfusionesLitoralDB;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void ServiceProvider_ConValidateScopesYValidateOnBuild_ConstruyeYResuelveTodosLosServicios()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddInfrastructure(DummySqlServerConnectionString);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        Assert.NotNull(sp.GetRequiredService<IServiceScopeFactory>());
        Assert.NotNull(sp.GetRequiredService<AppDbContext>());
        Assert.NotNull(sp.GetRequiredService<IUnitOfWork>());
        Assert.NotNull(sp.GetRequiredService<IExcelImportReader>());

        Assert.NotNull(sp.GetRequiredService<IAreaRepository>());
        Assert.NotNull(sp.GetRequiredService<IRolRepository>());
        Assert.NotNull(sp.GetRequiredService<IEmpleadoRepository>());
        Assert.NotNull(sp.GetRequiredService<IConceptoSalarialRepository>());
        Assert.NotNull(sp.GetRequiredService<IAsistenciaRepository>());
        Assert.NotNull(sp.GetRequiredService<IFeriadoRepository>());
        Assert.NotNull(sp.GetRequiredService<ILiquidacionRepository>());

        Assert.NotNull(sp.GetRequiredService<MotorLiquidacion>());
        Assert.NotNull(sp.GetRequiredService<CalculadoraConceptoResolver>());
        Assert.NotNull(sp.GetRequiredService<ICalculadoraDemoras>());
        Assert.NotNull(sp.GetRequiredService<ICalculadoraHorasExtras>());
        Assert.Equal(2, sp.GetServices<ICalculadoraConcepto>().Count());

        Assert.NotNull(sp.GetRequiredService<IAreaService>());
        Assert.NotNull(sp.GetRequiredService<IRolService>());
        Assert.NotNull(sp.GetRequiredService<IEmpleadoService>());
        Assert.NotNull(sp.GetRequiredService<IConceptoSalarialService>());
        Assert.NotNull(sp.GetRequiredService<IFeriadoService>());
        Assert.NotNull(sp.GetRequiredService<IImportacionExcelService>());
        Assert.NotNull(sp.GetRequiredService<ILiquidacionService>());
    }

    [Fact]
    public void ServiceProvider_ConValidateScopes_RechazaResolucionScopedEnRootYAislaScopes()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddInfrastructure(DummySqlServerConnectionString);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<AppDbContext>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IAreaService>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<ILiquidacionService>());

        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        using var scope1 = scopeFactory.CreateScope();
        using var scope2 = scopeFactory.CreateScope();

        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope2.ServiceProvider.GetRequiredService<AppDbContext>());
        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            scope2.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<IAreaService>(),
            scope2.ServiceProvider.GetRequiredService<IAreaService>());
        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<IImportacionExcelService>(),
            scope2.ServiceProvider.GetRequiredService<IImportacionExcelService>());
        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<IExcelImportReader>(),
            scope2.ServiceProvider.GetRequiredService<IExcelImportReader>());

        Assert.Same(
            scope1.ServiceProvider.GetRequiredService<MotorLiquidacion>(),
            scope2.ServiceProvider.GetRequiredService<MotorLiquidacion>());
    }

    [Fact]
    public async Task ScopeFactory_ConDbContextYDataSeeder_PermiteEjecutarServiciosPorScope()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddInfrastructure(DummySqlServerConnectionString);

        // Reemplaza la configuración SQL Server por SQLite en memoria manteniendo exactamente el grafo de servicios.
        var dbOptionDescriptors = services
            .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                        d.ServiceType == typeof(DbContextOptions) ||
                        d.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration") == true)
            .ToList();
        foreach (var descriptor in dbOptionDescriptors)
            services.Remove(descriptor);

        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        using (var initScope = scopeFactory.CreateScope())
        {
            var db = initScope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
            await DataSeeder.SeedAsync(db);
        }

        using (var queryScope = scopeFactory.CreateScope())
        {
            var areaService = queryScope.ServiceProvider.GetRequiredService<IAreaService>();
            var rolService = queryScope.ServiceProvider.GetRequiredService<IRolService>();
            var conceptoService = queryScope.ServiceProvider.GetRequiredService<IConceptoSalarialService>();
            var feriadoService = queryScope.ServiceProvider.GetRequiredService<IFeriadoService>();

            var areas = await areaService.ListarAsync();
            var roles = await rolService.ListarPorAreaAsync(null);
            var conceptos = await conceptoService.ListarAsync();
            var feriados = await feriadoService.ListarPorAnioAsync(2026);

            Assert.Equal(5, areas.Count);
            Assert.Equal(8, roles.Count);
            Assert.Equal(5, conceptos.Count);
            Assert.Equal(12, feriados.Count);
        }
    }
}
