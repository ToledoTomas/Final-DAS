namespace InfusionesLitoral.WinForms.Navigation;

/// <summary>
/// Fábrica de vistas WinForms resueltas mediante el contenedor de dependencias.
/// </summary>
public interface IViewFactory
{
    UserControl CrearVista<TView>() where TView : UserControl;
}
