using InfusionesLitoral.WinForms.Navigation;
using InfusionesLitoral.WinForms.Views;

namespace InfusionesLitoral.WinForms;

/// <summary>
/// Ventana principal (shell) de la aplicación con menú lateral de navegación y contenedor de vistas.
/// </summary>
public sealed class MainForm : Form
{
    private readonly IViewFactory _viewFactory;
    private readonly List<Button> _botonesNavegacion = [];

    private FlowLayoutPanel _menuLateral = null!;
    private Panel _panelContenido = null!;
    private UserControl? _vistaActual;
    private Button? _botonActivo;

    public MainForm(IViewFactory viewFactory)
    {
        _viewFactory = viewFactory ?? throw new ArgumentNullException(nameof(viewFactory));
        InicializarComponentes();
    }

    private void InicializarComponentes()
    {
        SuspendLayout();

        Text = "Infusiones del Litoral S.A. — Sistema de Liquidación de Sueldos";
        MinimumSize = new Size(1200, 720);
        Size = new Size(1360, 820);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiTheme.NeutralBackground;
        Font = UiTheme.FuenteNormal;

        _panelContenido = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.NeutralBackground,
            Padding = new Padding(20)
        };

        var sidebar = ConstruirSidebar();

        Controls.Add(_panelContenido);
        Controls.Add(sidebar);

        AgregarSeccionNavegacion("ADMINISTRACIÓN");
        AgregarBotonNavegacion<AreasRolesView>("Áreas y Roles");
        AgregarBotonNavegacion<EmpleadosView>("Empleados");
        AgregarBotonNavegacion<ConceptosView>("Conceptos Salariales");
        AgregarBotonNavegacion<FeriadosView>("Feriados");

        AgregarSeccionNavegacion("OPERACIONES");
        AgregarBotonNavegacion<ImportacionExcelView>("Importación Excel");
        AgregarBotonNavegacion<LiquidacionView>("Liquidación de Sueldos");
        AgregarBotonNavegacion<RecibosView>("Recibos y Netos");

        ResumeLayout(performLayout: false);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        if (_vistaActual is null && _botonesNavegacion.Count > 0)
            _botonesNavegacion[0].PerformClick();
    }

    private Panel ConstruirSidebar()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 248,
            BackColor = UiTheme.SidebarBackground
        };

        var headerMarca = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiTheme.SidebarBackground,
            Padding = new Padding(18, 18, 16, 14),
            Margin = new Padding(0)
        };
        headerMarca.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerMarca.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        headerMarca.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblEmpresa = new Label
        {
            Text = "Infusiones del Litoral S.A.",
            Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
            ForeColor = UiTheme.SidebarText,
            AutoSize = true,
            MaximumSize = new Size(212, 0),
            Margin = new Padding(0, 0, 0, 4)
        };

        var lblSistema = new Label
        {
            Text = "Liquidación de Sueldos",
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.SidebarMutedText,
            AutoSize = true,
            Margin = new Padding(0)
        };

        headerMarca.Controls.Add(lblEmpresa, 0, 0);
        headerMarca.Controls.Add(lblSistema, 0, 1);

        var separador = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = UiTheme.SidebarActive
        };

        _menuLateral = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = UiTheme.SidebarBackground,
            Padding = new Padding(12, 12, 12, 12)
        };
        _menuLateral.SizeChanged += (_, _) => AjustarAnchoControlesMenu();

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            BackColor = UiTheme.SidebarBackground,
            Padding = new Padding(18, 10, 16, 10)
        };

        var lblFooter = new Label
        {
            Text = "RR.HH. · Gestión Interna",
            Font = UiTheme.FuentePequena,
            ForeColor = UiTheme.SidebarMutedText,
            AutoSize = true,
            Dock = DockStyle.Left
        };
        footer.Controls.Add(lblFooter);

        sidebar.Controls.Add(_menuLateral);
        sidebar.Controls.Add(footer);
        sidebar.Controls.Add(separador);
        sidebar.Controls.Add(headerMarca);
        return sidebar;
    }

    private void AgregarSeccionNavegacion(string titulo)
    {
        var label = new Label
        {
            Text = titulo,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = UiTheme.SidebarMutedText,
            AutoSize = false,
            Height = 24,
            Width = CalcularAnchoItemMenu(),
            TextAlign = ContentAlignment.BottomLeft,
            Margin = new Padding(6, _menuLateral.Controls.Count == 0 ? 2 : 14, 0, 6)
        };
        _menuLateral.Controls.Add(label);
    }

    private void AgregarBotonNavegacion<TView>(string texto) where TView : UserControl
        => AgregarBotonNavegacion(texto, () => _viewFactory.CrearVista<TView>());

    private void AgregarBotonNavegacion(string texto, Func<UserControl> crearVista)
    {
        var boton = new Button
        {
            Text = $"  {texto}",
            TextAlign = ContentAlignment.MiddleLeft,
            Width = CalcularAnchoItemMenu(),
            Height = 42,
            FlatStyle = FlatStyle.Flat,
            BackColor = UiTheme.SidebarBackground,
            ForeColor = UiTheme.SidebarText,
            Font = UiTheme.FuenteNormal,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 2, 0, 2),
            UseVisualStyleBackColor = false
        };
        boton.FlatAppearance.BorderSize = 0;
        boton.FlatAppearance.MouseOverBackColor = UiTheme.SidebarHover;
        boton.Click += (_, _) => MostrarVista(boton, crearVista);

        _botonesNavegacion.Add(boton);
        _menuLateral.Controls.Add(boton);
    }

    private void MostrarVista(Button boton, Func<UserControl> crearVista)
    {
        UserControl nuevaVista;
        try
        {
            nuevaVista = crearVista();
        }
        catch (Exception ex)
        {
            UiTheme.MostrarError(this, $"No se pudo abrir la sección solicitada.\n\n{ex.Message}");
            return;
        }

        if (_vistaActual is not null)
        {
            _panelContenido.Controls.Remove(_vistaActual);
            _vistaActual.Dispose();
            _vistaActual = null;
        }

        nuevaVista.Dock = DockStyle.Fill;
        _panelContenido.Controls.Add(nuevaVista);
        _vistaActual = nuevaVista;

        MarcarBotonActivo(boton);
    }

    private void MarcarBotonActivo(Button botonSeleccionado)
    {
        if (_botonActivo is not null)
        {
            _botonActivo.BackColor = UiTheme.SidebarBackground;
            _botonActivo.Font = UiTheme.FuenteNormal;
            _botonActivo.FlatAppearance.MouseOverBackColor = UiTheme.SidebarHover;
        }

        _botonActivo = botonSeleccionado;
        _botonActivo.BackColor = UiTheme.SidebarActive;
        _botonActivo.Font = UiTheme.FuenteNegrita;
        _botonActivo.FlatAppearance.MouseOverBackColor = UiTheme.SidebarActive;
    }

    private int CalcularAnchoItemMenu()
        => Math.Max(180, _menuLateral.ClientSize.Width - _menuLateral.Padding.Horizontal - 4);

    private void AjustarAnchoControlesMenu()
    {
        var ancho = CalcularAnchoItemMenu();
        foreach (Control control in _menuLateral.Controls)
            control.Width = ancho;
    }
}
