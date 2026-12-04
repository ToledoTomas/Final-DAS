using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Navigation;

/// <summary>
/// Resuelve instancias transientes de vistas utilizando el proveedor de servicios.
/// </summary>
public sealed class ViewFactory : IViewFactory
{
    private readonly IServiceProvider _serviceProvider;

    public ViewFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    public UserControl CrearVista<TView>() where TView : UserControl
        => _serviceProvider.GetRequiredService<TView>();
}
