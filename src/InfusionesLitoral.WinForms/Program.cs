using InfusionesLitoral.Infrastructure;
using InfusionesLitoral.Infrastructure.Persistence;
using InfusionesLitoral.WinForms.Navigation;
using InfusionesLitoral.WinForms.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        System.Windows.Forms.Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        System.Windows.Forms.Application.ThreadException += (_, args) =>
            MessageBox.Show(
                $"Se produjo un error inesperado en la interfaz:\n\n{args.Exception.Message}",
                "Infusiones del Litoral S.A. — Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);

        string connectionString;
        try
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                .Build();

            connectionString = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                MessageBox.Show(
                    "No se encontró la cadena de conexión 'DefaultConnection' en appsettings.json.\n\n" +
                    "Verifique el archivo appsettings.json ubicado junto al ejecutable.",
                    "Configuración incompleta",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"No se pudo leer la configuración inicial desde appsettings.json:\n\n{ex.Message}",
                "Error de configuración",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        var services = new ServiceCollection();
        services.AddApplicationServices();
        services.AddInfrastructure(connectionString);

        services.AddSingleton<IViewFactory, ViewFactory>();
        services.AddTransient<MainForm>();
        services.AddTransient<AreasRolesView>();
        services.AddTransient<EmpleadosView>();
        services.AddTransient<ConceptosView>();
        services.AddTransient<FeriadosView>();
        services.AddTransient<ImportacionExcelView>();
        services.AddTransient<LiquidacionView>();
        services.AddTransient<RecibosView>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        try
        {
            // Se ejecuta fuera del hilo STA para conservar intacto el contexto de WinForms (diálogos de archivo, portapapeles).
            Task.Run(async () =>
            {
                using var scope = provider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.MigrateAsync().ConfigureAwait(false);
                await DataSeeder.SeedAsync(db).ConfigureAwait(false);
            }).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "No se pudo conectar o inicializar la base de datos SQL Server.\n\n" +
                $"Cadena configurada:\n{connectionString}\n\n" +
                $"Detalle del error:\n{ex.Message}\n\n" +
                "Verifique que la instancia de SQL Server / LocalDB esté en ejecución o ajuste " +
                "'ConnectionStrings:DefaultConnection' en el archivo appsettings.json.",
                "Error de conexión a base de datos",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        var mainForm = provider.GetRequiredService<MainForm>();
        System.Windows.Forms.Application.Run(mainForm);
    }
}
