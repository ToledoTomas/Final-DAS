using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista para la administración de empleados, asignación en cascada Área -> Rol y conceptos individuales.
/// </summary>
public sealed class EmpleadosView : UserControl
{
    private sealed record FiltroAreaItem(int? Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private sealed record AreaComboItem(int Id, string Nombre);

    private sealed record ConceptoCheckItem(ConceptoSalarialDto Concepto)
    {
        public int Id => Concepto.Id;

        public override string ToString()
        {
            var signo = Concepto.Tipo == TipoConcepto.Adicional ? "+" : "-";
            var valorTexto = Concepto.TipoCalculo == TipoCalculoConcepto.MontoFijo
                ? UiTheme.FormatearMoneda(Concepto.Valor)
                : $"{Concepto.Valor.ToString("0.##", UiTheme.CulturaArgentina)} %";
            return $"{Concepto.Nombre} ({signo} {valorTexto})";
        }
    }

    private readonly IServiceScopeFactory _scopeFactory;

    private ComboBox _cmbFiltroArea = null!;
    private TextBox _txtFiltroBusqueda = null!;
    private CheckBox _chkFiltroSoloActivos = null!;
    private Button _btnBuscar = null!;

    private DataGridView _dgvEmpleados = null!;
    private Label _lblCantidadEmpleados = null!;

    private Label _lblModo = null!;
    private NumericUpDown _nudLegajo = null!;
    private TextBox _txtDni = null!;
    private TextBox _txtNombre = null!;
    private TextBox _txtApellido = null!;
    private DateTimePicker _dtpFechaIngreso = null!;
    private TextBox _txtSueldoBase = null!;
    private ComboBox _cmbArea = null!;
    private ComboBox _cmbRol = null!;
    private CheckedListBox _clbConceptos = null!;
    private Button _btnNuevo = null!;
    private Button _btnGuardar = null!;
    private Button _btnEstado = null!;

    private List<AreaDto> _todasAreas = [];
    private List<AreaDto> _areasActivas = [];
    private int? _empleadoEditandoId;
    private bool _empleadoEditandoActivo;
    private int _solicitudSeleccionSeq;
    private int _solicitudRolesSeq;
    private bool _actualizandoUi;

    public EmpleadosView(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        InicializarComponentes();
    }

    private void InicializarComponentes()
    {
        SuspendLayout();
        BackColor = UiTheme.NeutralBackground;
        Font = UiTheme.FuenteNormal;
        Size = new Size(1080, 680);

        var header = UiTheme.CrearHeaderVista(
            "Empleados",
            "Administre el personal, su puesto (Área y Rol) y los conceptos salariales individuales asignados.");

        var filtrosCard = ConstruirBarraFiltros();

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.NeutralBackground,
            SplitterWidth = 10,
            Size = new Size(1060, 520),
            Panel1MinSize = 420,
            Panel2MinSize = 340,
            SplitterDistance = 600
        };

        split.Panel1.Controls.Add(ConstruirPanelGrilla());
        split.Panel2.Controls.Add(ConstruirPanelFormulario());

        Controls.Add(split);
        Controls.Add(filtrosCard);
        Controls.Add(header);

        Load += EmpleadosView_Load;
        ResumeLayout(performLayout: false);
    }

    private Control ConstruirBarraFiltros()
    {
        var card = UiTheme.CrearTarjeta(new Padding(12, 10, 12, 10));
        card.Dock = DockStyle.Top;
        card.AutoSize = true;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = UiTheme.CardBackground
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblArea = new Label
        {
            Text = "Área:",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 6, 0)
        };

        _cmbFiltroArea = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiTheme.FuenteNormal,
            Margin = new Padding(0, 2, 14, 2)
        };
        _cmbFiltroArea.SelectedIndexChanged += Filtro_Changed;

        var lblBuscar = new Label
        {
            Text = "Buscar:",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 6, 0)
        };

        _txtFiltroBusqueda = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            PlaceholderText = "Legajo, DNI, nombre o apellido...",
            Margin = new Padding(0, 2, 14, 2)
        };
        _txtFiltroBusqueda.KeyDown += TxtFiltroBusqueda_KeyDown;

        _chkFiltroSoloActivos = new CheckBox
        {
            Text = "Solo activos",
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextPrimary,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 5, 14, 0)
        };
        _chkFiltroSoloActivos.CheckedChanged += Filtro_Changed;

        _btnBuscar = UiTheme.CrearBotonPrimario("Filtrar", 90);
        _btnBuscar.Margin = new Padding(0);
        _btnBuscar.Click += Filtro_Changed;

        layout.Controls.Add(lblArea, 0, 0);
        layout.Controls.Add(_cmbFiltroArea, 1, 0);
        layout.Controls.Add(lblBuscar, 2, 0);
        layout.Controls.Add(_txtFiltroBusqueda, 3, 0);
        layout.Controls.Add(_chkFiltroSoloActivos, 4, 0);
        layout.Controls.Add(_btnBuscar, 5, 0);

        card.Controls.Add(layout);

        var wrapper = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 10),
            BackColor = UiTheme.NeutralBackground
        };
        wrapper.Controls.Add(card);
        return wrapper;
    }

    private Control ConstruirPanelGrilla()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.CardBackground
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblTitulo = UiTheme.CrearTituloSeccion("Nómina de Empleados");

        _dgvEmpleados = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvEmpleados);
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(EmpleadoDto.Legajo), "Legajo", 11F));
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(EmpleadoDto.Dni), "DNI", 13F));
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(EmpleadoDto.NombreCompleto), "Nombre y Apellido", 24F));
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(EmpleadoDto.AreaNombre), "Área", 16F));
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(EmpleadoDto.RolNombre), "Rol", 14F));
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaMoneda(nameof(EmpleadoDto.SueldoBase), "Sueldo Base", 14F));
        _dgvEmpleados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(EmpleadoDto.Activo), "Estado", 8F));

        _dgvEmpleados.CellFormatting += (_, e) =>
            UiTheme.FormatearEstadoEnGrilla(_dgvEmpleados, e, nameof(EmpleadoDto.Activo), item => ((EmpleadoDto)item).Activo);
        _dgvEmpleados.SelectionChanged += DgvEmpleados_SelectionChanged;

        _lblCantidadEmpleados = new Label
        {
            Text = "Mostrando 0 empleados",
            Font = UiTheme.FuentePequena,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        };

        layout.Controls.Add(lblTitulo, 0, 0);
        layout.Controls.Add(_dgvEmpleados, 0, 1);
        layout.Controls.Add(_lblCantidadEmpleados, 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    private Control ConstruirPanelFormulario()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;
        card.AutoScroll = true;

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = UiTheme.CardBackground
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        _lblModo = new Label
        {
            Text = "Nuevo empleado",
            Font = UiTheme.FuenteSubtitulo,
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        };

        _nudLegajo = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            Minimum = 0,
            Maximum = 999_999_999,
            DecimalPlaces = 0,
            ThousandsSeparator = false,
            Margin = new Padding(0, 0, 8, 0)
        };

        _txtDni = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 9
        };

        _txtNombre = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 100,
            Margin = new Padding(0, 0, 8, 0)
        };

        _txtApellido = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 100
        };

        _dtpFechaIngreso = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            Format = DateTimePickerFormat.Short,
            Margin = new Padding(0, 0, 8, 0)
        };

        _txtSueldoBase = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNegrita,
            ReadOnly = true,
            BackColor = UiTheme.NeutralBackground,
            ForeColor = UiTheme.TextPrimary,
            TextAlign = HorizontalAlignment.Right,
            TabStop = false
        };

        _cmbArea = new ComboBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cmbArea.SelectedIndexChanged += CmbArea_SelectedIndexChanged;

        _cmbRol = new ComboBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cmbRol.SelectedIndexChanged += (_, _) => ActualizarSueldoBaseVisual();

        _clbConceptos = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            CheckOnClick = true,
            Height = 125,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 12, 0, 0)
        };

        _btnNuevo = UiTheme.CrearBotonSecundario("Nuevo", 90);
        _btnGuardar = UiTheme.CrearBotonPrimario("Guardar", 105);
        _btnEstado = UiTheme.CrearBotonAdvertencia("Desactivar", 110);
        _btnEstado.Enabled = false;

        _btnNuevo.Click += BtnNuevo_Click;
        _btnGuardar.Click += BtnGuardar_Click;
        _btnEstado.Click += BtnEstado_Click;

        botones.Controls.AddRange([_btnNuevo, _btnGuardar, _btnEstado]);

        int row = 0;
        form.Controls.Add(_lblModo, 0, row);
        form.SetColumnSpan(_lblModo, 2);

        row++;
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Legajo"), 0, row);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("DNI (7 a 9 dígitos)"), 1, row);
        row++;
        form.Controls.Add(_nudLegajo, 0, row);
        form.Controls.Add(_txtDni, 1, row);

        row++;
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Nombre"), 0, row);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Apellido"), 1, row);
        row++;
        form.Controls.Add(_txtNombre, 0, row);
        form.Controls.Add(_txtApellido, 1, row);

        row++;
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Fecha de ingreso"), 0, row);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Sueldo Base (según rol)"), 1, row);
        row++;
        form.Controls.Add(_dtpFechaIngreso, 0, row);
        form.Controls.Add(_txtSueldoBase, 1, row);

        row++;
        var lblArea = UiTheme.CrearEtiquetaCampo("Área");
        form.Controls.Add(lblArea, 0, row);
        form.SetColumnSpan(lblArea, 2);
        row++;
        form.Controls.Add(_cmbArea, 0, row);
        form.SetColumnSpan(_cmbArea, 2);

        row++;
        var lblRol = UiTheme.CrearEtiquetaCampo("Rol");
        form.Controls.Add(lblRol, 0, row);
        form.SetColumnSpan(lblRol, 2);
        row++;
        form.Controls.Add(_cmbRol, 0, row);
        form.SetColumnSpan(_cmbRol, 2);

        row++;
        var lblConceptos = UiTheme.CrearEtiquetaCampo("Conceptos salariales individuales (no globales)");
        form.Controls.Add(lblConceptos, 0, row);
        form.SetColumnSpan(lblConceptos, 2);
        row++;
        form.Controls.Add(_clbConceptos, 0, row);
        form.SetColumnSpan(_clbConceptos, 2);

        row++;
        form.Controls.Add(botones, 0, row);
        form.SetColumnSpan(botones, 2);

        card.Controls.Add(form);
        return card;
    }

    private async void EmpleadosView_Load(object? sender, EventArgs e)
    {
        try
        {
            await CargarCatalogosInicialesAsync();
            await CargarEmpleadosAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudieron cargar los datos de empleados.\n\n{ex.Message}");
        }
    }

    private async void Filtro_Changed(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await CargarEmpleadosAsync(_empleadoEditandoId);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al filtrar empleados.\n\n{ex.Message}");
        }
    }

    private async void TxtFiltroBusqueda_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter)
            return;

        e.SuppressKeyPress = true;
        try
        {
            await CargarEmpleadosAsync(_empleadoEditandoId);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al buscar empleados.\n\n{ex.Message}");
        }
    }

    private async void DgvEmpleados_SelectionChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await SincronizarEmpleadoSeleccionadoAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cargar el detalle del empleado.\n\n{ex.Message}");
        }
    }

    private async void CmbArea_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            if (_cmbArea.SelectedValue is int areaId && areaId > 0)
                await CargarRolesDeAreaAsync(areaId, rolIdASeleccionar: null);
            else
                LimpiarComboRoles();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cargar los roles del área.\n\n{ex.Message}");
        }
    }

    private async void BtnNuevo_Click(object? sender, EventArgs e)
    {
        try
        {
            await PrepararNuevoEmpleadoAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al preparar el alta de empleado.\n\n{ex.Message}");
        }
    }

    private async void BtnGuardar_Click(object? sender, EventArgs e)
    {
        try
        {
            if (_empleadoEditandoId is null && _nudLegajo.Value <= 0)
            {
                UiTheme.MostrarAdvertencia(this, "El número de legajo debe ser mayor a cero.");
                _nudLegajo.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(_txtDni.Text))
            {
                UiTheme.MostrarAdvertencia(this, "Ingrese el DNI del empleado.");
                _txtDni.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(_txtNombre.Text) || string.IsNullOrWhiteSpace(_txtApellido.Text))
            {
                UiTheme.MostrarAdvertencia(this, "Nombre y apellido son obligatorios.");
                return;
            }

            if (_cmbArea.SelectedValue is not int areaId || areaId <= 0)
            {
                UiTheme.MostrarAdvertencia(this, "Seleccione un área válida.");
                return;
            }

            if (_cmbRol.SelectedValue is not int rolId || rolId <= 0)
            {
                UiTheme.MostrarAdvertencia(this, "Seleccione un rol válido para el área.");
                return;
            }

            var fechaIngreso = DateOnly.FromDateTime(_dtpFechaIngreso.Value.Date);
            var dni = _txtDni.Text.Trim();
            var nombre = _txtNombre.Text.Trim();
            var apellido = _txtApellido.Text.Trim();
            var conceptosIds = ObtenerConceptosMarcados();

            SetBusy(true);
            int empleadoGuardadoId;
            string? advertenciaConceptos = null;

            using (var scope = _scopeFactory.CreateScope())
            {
                var empleadoService = scope.ServiceProvider.GetRequiredService<IEmpleadoService>();

                var resEmpleado = _empleadoEditandoId is null
                    ? await empleadoService.CrearAsync(new CrearEmpleadoDto(
                        (int)_nudLegajo.Value, dni, nombre, apellido, fechaIngreso, areaId, rolId))
                    : await empleadoService.ActualizarAsync(new ActualizarEmpleadoDto(
                        _empleadoEditandoId.Value, dni, nombre, apellido, fechaIngreso, areaId, rolId));

                if (IsDisposed)
                    return;

                if (resEmpleado.IsFailure)
                {
                    UiTheme.MostrarError(this, resEmpleado.Error);
                    return;
                }

                empleadoGuardadoId = resEmpleado.Value!.Id;

                var resConceptos = await empleadoService.AsignarConceptosAsync(empleadoGuardadoId, conceptosIds);
                if (IsDisposed)
                    return;

                if (resConceptos.IsFailure)
                    advertenciaConceptos = resConceptos.Error;
            }

            var visibleEnGrilla = await CargarEmpleadosAsync(empleadoGuardadoId);
            if (IsDisposed)
                return;

            if (advertenciaConceptos is not null)
                UiTheme.MostrarAdvertencia(this, $"El empleado se guardó, pero hubo un error al asignar conceptos:\n\n{advertenciaConceptos}");
            else if (!visibleEnGrilla)
                UiTheme.MostrarExito(this, "Empleado guardado correctamente. No figura en el listado actual debido a los filtros aplicados.");
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al guardar el empleado.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async void BtnEstado_Click(object? sender, EventArgs e)
    {
        try
        {
            if (_empleadoEditandoId is null)
                return;

            var nuevoEstado = !_empleadoEditandoActivo;
            var accion = nuevoEstado ? "activar" : "desactivar";
            if (!UiTheme.Confirmar(this, $"¿Desea {accion} al empleado \"{_txtNombre.Text.Trim()} {_txtApellido.Text.Trim()}\"?"))
                return;

            var id = _empleadoEditandoId.Value;
            SetBusy(true);
            using (var scope = _scopeFactory.CreateScope())
            {
                var empleadoService = scope.ServiceProvider.GetRequiredService<IEmpleadoService>();
                var res = await empleadoService.CambiarEstadoAsync(id, nuevoEstado);

                if (IsDisposed)
                    return;

                if (res.IsFailure)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }
            }

            await CargarEmpleadosAsync(id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cambiar el estado del empleado.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async Task CargarCatalogosInicialesAsync()
    {
        List<AreaDto> todasAreas;
        List<ConceptoSalarialDto> conceptosNoGlobales;

        using (var scope = _scopeFactory.CreateScope())
        {
            var areaService = scope.ServiceProvider.GetRequiredService<IAreaService>();
            var conceptoService = scope.ServiceProvider.GetRequiredService<IConceptoSalarialService>();

            todasAreas = (await areaService.ListarAsync(soloActivas: false)).ToList();
            conceptosNoGlobales = (await conceptoService.ListarNoGlobalesActivosAsync()).ToList();
        }

        if (IsDisposed)
            return;

        _todasAreas = todasAreas;
        _areasActivas = todasAreas.Where(a => a.Activo).ToList();

        _actualizandoUi = true;
        try
        {
            var itemsFiltro = new List<FiltroAreaItem> { new(null, "Todas las áreas") };
            itemsFiltro.AddRange(_todasAreas.Select(a => new FiltroAreaItem(a.Id, a.Nombre)));

            _cmbFiltroArea.DisplayMember = nameof(FiltroAreaItem.Nombre);
            _cmbFiltroArea.DataSource = itemsFiltro;
            _cmbFiltroArea.SelectedIndex = 0;

            _clbConceptos.Items.Clear();
            foreach (var concepto in conceptosNoGlobales)
                _clbConceptos.Items.Add(new ConceptoCheckItem(concepto), false);

            ConfigurarComboAreaFormulario(_areasActivas, null);
        }
        finally
        {
            _actualizandoUi = false;
        }
    }

    private async Task<bool> CargarEmpleadosAsync(int? empleadoIdASeleccionar = null)
    {
        var filtroAreaId = _cmbFiltroArea.SelectedItem is FiltroAreaItem filtro ? filtro.Id : null;
        var busqueda = string.IsNullOrWhiteSpace(_txtFiltroBusqueda.Text) ? null : _txtFiltroBusqueda.Text.Trim();
        var soloActivos = _chkFiltroSoloActivos.Checked;

        List<EmpleadoDto> empleados;
        using (var scope = _scopeFactory.CreateScope())
        {
            var empleadoService = scope.ServiceProvider.GetRequiredService<IEmpleadoService>();
            empleados = (await empleadoService.ListarAsync(filtroAreaId, busqueda, soloActivos)).ToList();
        }

        if (IsDisposed)
            return false;

        bool encontrado;
        _actualizandoUi = true;
        try
        {
            _dgvEmpleados.DataSource = empleados;
            _lblCantidadEmpleados.Text = empleados.Count == 1
                ? "Mostrando 1 empleado"
                : $"Mostrando {empleados.Count} empleados";

            encontrado = UiTheme.SeleccionarFila<EmpleadoDto>(
                _dgvEmpleados,
                empleadoIdASeleccionar.HasValue ? e => e.Id == empleadoIdASeleccionar.Value : null);
        }
        finally
        {
            _actualizandoUi = false;
        }

        await SincronizarEmpleadoSeleccionadoAsync();
        return encontrado;
    }

    private async Task SincronizarEmpleadoSeleccionadoAsync()
    {
        var empleado = _dgvEmpleados.SelectedRows.Count > 0
            ? _dgvEmpleados.SelectedRows[0].DataBoundItem as EmpleadoDto
            : null;

        if (empleado is null)
        {
            await PrepararNuevoEmpleadoAsync(limpiarSeleccionGrilla: false);
            return;
        }

        var seq = ++_solicitudSeleccionSeq;
        EmpleadoDetalleDto? detalle;
        using (var scope = _scopeFactory.CreateScope())
        {
            var empleadoService = scope.ServiceProvider.GetRequiredService<IEmpleadoService>();
            var res = await empleadoService.ObtenerPorIdAsync(empleado.Id);
            if (IsDisposed || seq != _solicitudSeleccionSeq)
                return;

            if (res.IsFailure || res.Value is null)
            {
                UiTheme.MostrarError(this, res.Error);
                return;
            }

            detalle = res.Value;
        }

        _actualizandoUi = true;
        try
        {
            _empleadoEditandoId = detalle.Id;
            _empleadoEditandoActivo = detalle.Activo;
            _lblModo.Text = $"Editando empleado · Legajo {detalle.Legajo}";

            _nudLegajo.Value = Math.Clamp(detalle.Legajo, _nudLegajo.Minimum, _nudLegajo.Maximum);
            _nudLegajo.Enabled = false;
            _txtDni.Text = detalle.Dni;
            _txtNombre.Text = detalle.Nombre;
            _txtApellido.Text = detalle.Apellido;

            var fechaDt = detalle.FechaIngreso.ToDateTime(TimeOnly.MinValue);
            if (fechaDt < _dtpFechaIngreso.MinDate) fechaDt = _dtpFechaIngreso.MinDate;
            if (fechaDt > _dtpFechaIngreso.MaxDate) fechaDt = _dtpFechaIngreso.MaxDate;
            _dtpFechaIngreso.Value = fechaDt;

            var areasParaCombo = _areasActivas.ToList();
            if (areasParaCombo.All(a => a.Id != detalle.AreaId))
            {
                var areaInactiva = _todasAreas.FirstOrDefault(a => a.Id == detalle.AreaId);
                if (areaInactiva is not null)
                    areasParaCombo.Add(areaInactiva);
            }

            ConfigurarComboAreaFormulario(areasParaCombo, detalle.AreaId);

            var asignados = detalle.ConceptoIds.ToHashSet();
            for (int i = 0; i < _clbConceptos.Items.Count; i++)
            {
                var item = (ConceptoCheckItem)_clbConceptos.Items[i];
                _clbConceptos.SetItemChecked(i, asignados.Contains(item.Id));
            }

            UiTheme.AplicarEstiloEstadoBoton(_btnEstado, detalle.Activo);
            _btnEstado.Enabled = true;
        }
        finally
        {
            _actualizandoUi = false;
        }

        await CargarRolesDeAreaAsync(detalle.AreaId, detalle.RolId);
    }

    private void ConfigurarComboAreaFormulario(List<AreaDto> areas, int? areaIdASeleccionar)
    {
        var items = areas
            .Select(a => new AreaComboItem(a.Id, a.Activo ? a.Nombre : $"{a.Nombre} (Inactiva)"))
            .ToList();

        _cmbArea.DisplayMember = nameof(AreaComboItem.Nombre);
        _cmbArea.ValueMember = nameof(AreaComboItem.Id);
        _cmbArea.DataSource = items;

        if (areaIdASeleccionar.HasValue && items.Any(i => i.Id == areaIdASeleccionar.Value))
            _cmbArea.SelectedValue = areaIdASeleccionar.Value;
        else if (items.Count > 0)
            _cmbArea.SelectedIndex = 0;
    }

    private async Task CargarRolesDeAreaAsync(int areaId, int? rolIdASeleccionar)
    {
        var seq = ++_solicitudRolesSeq;
        List<RolDto> roles;
        using (var scope = _scopeFactory.CreateScope())
        {
            var rolService = scope.ServiceProvider.GetRequiredService<IRolService>();
            roles = (await rolService.ListarPorAreaAsync(areaId, soloActivos: true)).ToList();

            if (IsDisposed || seq != _solicitudRolesSeq)
                return;

            if (rolIdASeleccionar.HasValue && roles.All(r => r.Id != rolIdASeleccionar.Value))
            {
                var todosRolesArea = await rolService.ListarPorAreaAsync(areaId, soloActivos: false);
                if (IsDisposed || seq != _solicitudRolesSeq)
                    return;

                var rolActual = todosRolesArea.FirstOrDefault(r => r.Id == rolIdASeleccionar.Value);
                if (rolActual is not null)
                    roles.Add(rolActual with { Nombre = $"{rolActual.Nombre} (Inactivo)" });
            }
        }

        if (IsDisposed || seq != _solicitudRolesSeq)
            return;

        _actualizandoUi = true;
        try
        {
            _cmbRol.DisplayMember = nameof(RolDto.Nombre);
            _cmbRol.ValueMember = nameof(RolDto.Id);
            _cmbRol.DataSource = roles;

            if (rolIdASeleccionar.HasValue && roles.Any(r => r.Id == rolIdASeleccionar.Value))
                _cmbRol.SelectedValue = rolIdASeleccionar.Value;
            else if (roles.Count > 0)
                _cmbRol.SelectedIndex = 0;
        }
        finally
        {
            _actualizandoUi = false;
        }

        ActualizarSueldoBaseVisual();
    }

    private void LimpiarComboRoles()
    {
        _actualizandoUi = true;
        try
        {
            _cmbRol.DataSource = Array.Empty<RolDto>();
        }
        finally
        {
            _actualizandoUi = false;
        }

        ActualizarSueldoBaseVisual();
    }

    private void ActualizarSueldoBaseVisual()
    {
        _txtSueldoBase.Text = _cmbRol.SelectedItem is RolDto rol
            ? UiTheme.FormatearMoneda(rol.SueldoBase)
            : UiTheme.FormatearMoneda(0M);
    }

    private async Task PrepararNuevoEmpleadoAsync(bool limpiarSeleccionGrilla = true)
    {
        ++_solicitudSeleccionSeq;

        _actualizandoUi = true;
        try
        {
            if (limpiarSeleccionGrilla)
                _dgvEmpleados.ClearSelection();

            _empleadoEditandoId = null;
            _empleadoEditandoActivo = true;
            _lblModo.Text = "Nuevo empleado";

            _nudLegajo.Enabled = true;
            _nudLegajo.Value = 0;
            _txtDni.Clear();
            _txtNombre.Clear();
            _txtApellido.Clear();
            _dtpFechaIngreso.Value = DateTime.Today;

            for (int i = 0; i < _clbConceptos.Items.Count; i++)
                _clbConceptos.SetItemChecked(i, false);

            _btnEstado.Enabled = false;

            ConfigurarComboAreaFormulario(_areasActivas, _areasActivas.FirstOrDefault()?.Id);
        }
        finally
        {
            _actualizandoUi = false;
        }

        if (_cmbArea.SelectedValue is int areaId && areaId > 0)
            await CargarRolesDeAreaAsync(areaId, null);
        else
            LimpiarComboRoles();

        if (limpiarSeleccionGrilla && !IsDisposed)
            _nudLegajo.Focus();
    }

    private List<int> ObtenerConceptosMarcados()
    {
        var ids = new List<int>();
        foreach (var item in _clbConceptos.CheckedItems)
        {
            if (item is ConceptoCheckItem checkItem)
                ids.Add(checkItem.Id);
        }
        return ids;
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _btnBuscar.Enabled = !busy;
        _btnNuevo.Enabled = !busy;
        _btnGuardar.Enabled = !busy;
        _btnEstado.Enabled = !busy && _empleadoEditandoId is not null;
    }
}
