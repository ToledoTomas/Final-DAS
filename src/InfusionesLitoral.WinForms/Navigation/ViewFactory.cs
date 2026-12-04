using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Navigation;

/// <summary>
/// Crea instancias transientes de vistas mediante el contenedor de servicios sin retener su ciclo de vida en el proveedor raíz.
/// </summary>
public sealed class ViewFactory : IViewFactory
{
    private readonly IServiceProvider _serviceProvider;

    public ViewFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    public UserControl CrearVista<TView>() where TView : UserControl
        => ActivatorUtilities.CreateInstance<TView>(_serviceProvider);
}
