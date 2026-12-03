using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Services;
using InfusionesLitoral.Infrastructure.Excel;
using InfusionesLitoral.Infrastructure.Persistence;
using InfusionesLitoral.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.Infrastructure;

/// <summary>
/// Extensiones de registro de dependencias para las capas Application e Infrastructure.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ICalculadoraConcepto, CalculadoraMontoFijoStrategy>();
        services.AddSingleton<ICalculadoraConcepto, CalculadoraPorcentajeStrategy>();
        services.AddSingleton<CalculadoraConceptoResolver>();
        services.AddSingleton<ICalculadoraDemoras, CalculadoraDemorasEstandar>();
        services.AddSingleton<ICalculadoraHorasExtras, CalculadoraHorasExtrasEstandar>();
        services.AddSingleton<MotorLiquidacion>();

        services.AddScoped<IAreaService, AreaService>();
        services.AddScoped<IRolService, RolService>();
        services.AddScoped<IEmpleadoService, EmpleadoService>();
        services.AddScoped<IConceptoSalarialService, ConceptoSalarialService>();
        services.AddScoped<IFeriadoService, FeriadoService>();
        services.AddScoped<IImportacionExcelService, ImportacionExcelService>();
        services.AddScoped<ILiquidacionService, LiquidacionService>();

        return services;
    }

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAreaRepository, AreaRepository>();
        services.AddScoped<IRolRepository, RolRepository>();
        services.AddScoped<IEmpleadoRepository, EmpleadoRepository>();
        services.AddScoped<IConceptoSalarialRepository, ConceptoSalarialRepository>();
        services.AddScoped<IAsistenciaRepository, AsistenciaRepository>();
        services.AddScoped<IFeriadoRepository, FeriadoRepository>();
        services.AddScoped<ILiquidacionRepository, LiquidacionRepository>();
        services.AddScoped<IExcelImportReader, ClosedXmlExcelImportReader>();

        return services;
    }
}
