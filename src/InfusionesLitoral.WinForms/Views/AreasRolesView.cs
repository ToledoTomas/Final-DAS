using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista maestro-detalle para la administración de áreas funcionales y sus roles salariales.
/// </summary>
public sealed class AreasRolesView : UserControl
{
    private sealed record AreaComboItem(int Id, string Nombre);

    private readonly IServiceScopeFactory _scopeFactory;

    private DataGridView _dgvAreas = null!;
    private CheckBox _chkAreasSoloActivas = null!;
    private Label _lblAreaModo = null!;
    private TextBox _txtAreaNombre = null!;
    private Button _btnAreaNuevo = null!;
    private Button _btnAreaGuardar = null!;
    private Button _btnAreaEstado = null!;

    private Label _lblRolesTitulo = null!;
    private CheckBox _chkRolesSoloActivos = null!;
    private DataGridView _dgvRoles = null!;
    private Label _lblRolModo = null!;
    private TextBox _txtRolNombre = null!;
    private NumericUpDown _nudRolSueldoBase = null!;
    private ComboBox _cmbRolArea = null!;
    private Button _btnRolNuevo = null!;
    private Button _btnRolGuardar = null!;
    private Button _btnRolEstado = null!;

    private List<AreaDto> _todasAreas = [];
    private AreaDto? _areaSeleccionada;
    private int? _areaEditandoId;
    private RolDto? _rolSeleccionado;
    private int? _rolEditandoId;
    private int _solicitudAreasSeq;
    private int _solicitudRolesSeq;
    private bool _actualizandoUi;

    public AreasRolesView(IServiceScopeFactory scopeFactory)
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
            "Áreas y Roles",
            "Administre la estructura organizacional de la empresa y defina el sueldo base por rol.");

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.NeutralBackground,
            SplitterWidth = 10,
            Size = new Size(1060, 600),
            Panel1MinSize = 280,
            Panel2MinSize = 380,
            SplitterDistance = 400
        };

        split.Panel1.Controls.Add(ConstruirPanelAreas());
        split.Panel2.Controls.Add(ConstruirPanelRoles());

        Controls.Add(split);
        Controls.Add(header);

        Load += AreasRolesView_Load;
        ResumeLayout(performLayout: false);
    }

    private Control ConstruirPanelAreas()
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

        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblTitulo = UiTheme.CrearTituloSeccion("Áreas");
        lblTitulo.Margin = new Padding(0);

        _chkAreasSoloActivas = new CheckBox
        {
            Text = "Solo activas",
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextMuted,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 2, 0, 0)
        };
        _chkAreasSoloActivas.CheckedChanged += ChkAreasSoloActivas_CheckedChanged;

        topBar.Controls.Add(lblTitulo, 0, 0);
        topBar.Controls.Add(_chkAreasSoloActivas, 1, 0);

        _dgvAreas = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvAreas);
        _dgvAreas.Columns.Add(UiTheme.CrearColumnaTexto(nameof(AreaDto.Nombre), "Nombre", 72F));
        _dgvAreas.Columns.Add(UiTheme.CrearColumnaTexto(nameof(AreaDto.Activo), "Estado", 28F));
        _dgvAreas.CellFormatting += (_, e) =>
            UiTheme.FormatearEstadoEnGrilla(_dgvAreas, e, nameof(AreaDto.Activo), item => ((AreaDto)item).Activo);
        _dgvAreas.SelectionChanged += DgvAreas_SelectionChanged;

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            Padding = new Padding(0, 10, 0, 0)
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _lblAreaModo = new Label
        {
            Text = "Nueva área",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        _txtAreaNombre = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 100
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        _btnAreaNuevo = UiTheme.CrearBotonSecundario("Nuevo", 90);
        _btnAreaGuardar = UiTheme.CrearBotonPrimario("Guardar", 100);
        _btnAreaEstado = UiTheme.CrearBotonAdvertencia("Desactivar", 110);
        _btnAreaEstado.Enabled = false;

        _btnAreaNuevo.Click += (_, _) => PrepararNuevaArea();
        _btnAreaGuardar.Click += BtnAreaGuardar_Click;
        _btnAreaEstado.Click += BtnAreaEstado_Click;

        botones.Controls.AddRange([_btnAreaNuevo, _btnAreaGuardar, _btnAreaEstado]);

        form.Controls.Add(_lblAreaModo, 0, 0);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Nombre del área"), 0, 1);
        form.Controls.Add(_txtAreaNombre, 0, 2);
        form.Controls.Add(botones, 0, 3);

        layout.Controls.Add(topBar, 0, 0);
        layout.Controls.Add(_dgvAreas, 0, 1);
        layout.Controls.Add(form, 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    private Control ConstruirPanelRoles()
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

        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _lblRolesTitulo = UiTheme.CrearTituloSeccion("Roles del área");
        _lblRolesTitulo.Margin = new Padding(0);

        _chkRolesSoloActivos = new CheckBox
        {
            Text = "Solo activos",
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextMuted,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 2, 0, 0)
        };
        _chkRolesSoloActivos.CheckedChanged += ChkRolesSoloActivos_CheckedChanged;

        topBar.Controls.Add(_lblRolesTitulo, 0, 0);
        topBar.Controls.Add(_chkRolesSoloActivos, 1, 0);

        _dgvRoles = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvRoles);
        _dgvRoles.Columns.Add(UiTheme.CrearColumnaTexto(nameof(RolDto.Nombre), "Rol", 46F));
        _dgvRoles.Columns.Add(UiTheme.CrearColumnaMoneda(nameof(RolDto.SueldoBase), "Sueldo Base", 34F));
        _dgvRoles.Columns.Add(UiTheme.CrearColumnaTexto(nameof(RolDto.Activo), "Estado", 20F));
        _dgvRoles.CellFormatting += (_, e) =>
            UiTheme.FormatearEstadoEnGrilla(_dgvRoles, e, nameof(RolDto.Activo), item => ((RolDto)item).Activo);
        _dgvRoles.SelectionChanged += DgvRoles_SelectionChanged;

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(0, 10, 0, 0)
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));

        _lblRolModo = new Label
        {
            Text = "Nuevo rol",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        _txtRolNombre = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 100,
            Margin = new Padding(0, 0, 10, 0)
        };

        _nudRolSueldoBase = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DecimalPlaces = 2,
            Minimum = 0M,
            Maximum = 999_999_999M,
            Increment = 10_000M,
            ThousandsSeparator = true,
            TextAlign = HorizontalAlignment.Right
        };

        _cmbRolArea = new ComboBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        _btnRolNuevo = UiTheme.CrearBotonSecundario("Nuevo", 90);
        _btnRolGuardar = UiTheme.CrearBotonPrimario("Guardar", 100);
        _btnRolEstado = UiTheme.CrearBotonAdvertencia("Desactivar", 110);
        _btnRolEstado.Enabled = false;

        _btnRolNuevo.Click += (_, _) => PrepararNuevoRol();
        _btnRolGuardar.Click += BtnRolGuardar_Click;
        _btnRolEstado.Click += BtnRolEstado_Click;

        botones.Controls.AddRange([_btnRolNuevo, _btnRolGuardar, _btnRolEstado]);

        form.Controls.Add(_lblRolModo, 0, 0);
        form.SetColumnSpan(_lblRolModo, 2);

        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Nombre del rol"), 0, 1);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Sueldo Base ($)"), 1, 1);
        form.Controls.Add(_txtRolNombre, 0, 2);
        form.Controls.Add(_nudRolSueldoBase, 1, 2);

        var lblRolArea = UiTheme.CrearEtiquetaCampo("Área asignada");
        form.Controls.Add(lblRolArea, 0, 3);
        form.SetColumnSpan(lblRolArea, 2);
        form.Controls.Add(_cmbRolArea, 0, 4);
        form.SetColumnSpan(_cmbRolArea, 2);

        form.Controls.Add(botones, 0, 5);
        form.SetColumnSpan(botones, 2);

        layout.Controls.Add(topBar, 0, 0);
        layout.Controls.Add(_dgvRoles, 0, 1);
        layout.Controls.Add(form, 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    private async void AreasRolesView_Load(object? sender, EventArgs e)
    {
        try
        {
            await CargarAreasAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudieron cargar las áreas y roles.\n\n{ex.Message}");
        }
    }

    private async void ChkAreasSoloActivas_CheckedChanged(object? sender, EventArgs e)
    {
        try
        {
            await CargarAreasAsync(_areaSeleccionada?.Id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudo actualizar la lista de áreas.\n\n{ex.Message}");
        }
    }

    private async void ChkRolesSoloActivos_CheckedChanged(object? sender, EventArgs e)
    {
        try
        {
            if (_areaSeleccionada is not null)
                await CargarRolesAreaAsync(_areaSeleccionada.Id, _rolSeleccionado?.Id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudo actualizar la lista de roles.\n\n{ex.Message}");
        }
    }

    private async void DgvAreas_SelectionChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await SincronizarAreaSeleccionadaAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cargar los roles del área seleccionada.\n\n{ex.Message}");
        }
    }

    private void DgvRoles_SelectionChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        SincronizarRolSeleccionado();
    }

    private async void BtnAreaGuardar_Click(object? sender, EventArgs e)
    {
        try
        {
            var nombre = _txtAreaNombre.Text.Trim();
            if (string.IsNullOrWhiteSpace(nombre))
            {
                UiTheme.MostrarAdvertencia(this, "Ingrese el nombre del área.");
                _txtAreaNombre.Focus();
                return;
            }

            SetBusy(true);
            AreaDto? guardada;
            using (var scope = _scopeFactory.CreateScope())
            {
                var areaService = scope.ServiceProvider.GetRequiredService<IAreaService>();
                var resultado = _areaEditandoId is null
                    ? await areaService.CrearAsync(new CrearAreaDto(nombre))
                    : await areaService.ActualizarAsync(new ActualizarAreaDto(_areaEditandoId.Value, nombre));

                if (IsDisposed)
                    return;

                if (resultado.IsFailure)
                {
                    UiTheme.MostrarError(this, resultado.Error);
                    return;
                }

                guardada = resultado.Value;
            }

            await CargarAreasAsync(guardada?.Id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al guardar el área.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async void BtnAreaEstado_Click(object? sender, EventArgs e)
    {
        try
        {
            if (_areaSeleccionada is null)
                return;

            var nuevoEstado = !_areaSeleccionada.Activo;
            var accion = nuevoEstado ? "activar" : "desactivar";
            if (!UiTheme.Confirmar(this, $"¿Desea {accion} el área \"{_areaSeleccionada.Nombre}\"?"))
                return;

            var areaId = _areaSeleccionada.Id;
            SetBusy(true);
            using (var scope = _scopeFactory.CreateScope())
            {
                var areaService = scope.ServiceProvider.GetRequiredService<IAreaService>();
                var resultado = await areaService.CambiarEstadoAsync(areaId, nuevoEstado);

                if (IsDisposed)
                    return;

                if (resultado.IsFailure)
                {
                    UiTheme.MostrarError(this, resultado.Error);
                    return;
                }
            }

            await CargarAreasAsync(areaId);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cambiar el estado del área.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async void BtnRolGuardar_Click(object? sender, EventArgs e)
    {
        try
        {
            var nombre = _txtRolNombre.Text.Trim();
            if (string.IsNullOrWhiteSpace(nombre))
            {
                UiTheme.MostrarAdvertencia(this, "Ingrese el nombre del rol.");
                _txtRolNombre.Focus();
                return;
            }

            if (_cmbRolArea.SelectedValue is not int areaId || areaId <= 0)
            {
                UiTheme.MostrarAdvertencia(this, "Seleccione un área válida para el rol.");
                return;
            }

            var sueldoBase = _nudRolSueldoBase.Value;
            if (sueldoBase <= 0M)
            {
                UiTheme.MostrarAdvertencia(this, "El sueldo base debe ser mayor a cero.");
                _nudRolSueldoBase.Focus();
                return;
            }

            SetBusy(true);
            RolDto? rolGuardado;
            using (var scope = _scopeFactory.CreateScope())
            {
                var rolService = scope.ServiceProvider.GetRequiredService<IRolService>();
                var resultado = _rolEditandoId is null
                    ? await rolService.CrearAsync(new CrearRolDto(nombre, areaId, sueldoBase))
                    : await rolService.ActualizarAsync(new ActualizarRolDto(_rolEditandoId.Value, nombre, areaId, sueldoBase));

                if (IsDisposed)
                    return;

                if (resultado.IsFailure)
                {
                    UiTheme.MostrarError(this, resultado.Error);
                    return;
                }

                rolGuardado = resultado.Value;
            }

            if (rolGuardado is not null && _areaSeleccionada?.Id != rolGuardado.AreaId)
            {
                await CargarAreasAsync(rolGuardado.AreaId, rolGuardado.Id);
            }
            else if (_areaSeleccionada is not null)
            {
                await CargarRolesAreaAsync(_areaSeleccionada.Id, rolGuardado?.Id);
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al guardar el rol.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async void BtnRolEstado_Click(object? sender, EventArgs e)
    {
        try
        {
            if (_rolSeleccionado is null || _areaSeleccionada is null)
                return;

            var nuevoEstado = !_rolSeleccionado.Activo;
            var accion = nuevoEstado ? "activar" : "desactivar";
            if (!UiTheme.Confirmar(this, $"¿Desea {accion} el rol \"{_rolSeleccionado.Nombre}\"?"))
                return;

            var rolId = _rolSeleccionado.Id;
            var areaId = _areaSeleccionada.Id;

            SetBusy(true);
            using (var scope = _scopeFactory.CreateScope())
            {
                var rolService = scope.ServiceProvider.GetRequiredService<IRolService>();
                var resultado = await rolService.CambiarEstadoAsync(rolId, nuevoEstado);

                if (IsDisposed)
                    return;

                if (resultado.IsFailure)
                {
                    UiTheme.MostrarError(this, resultado.Error);
                    return;
                }
            }

            await CargarRolesAreaAsync(areaId, rolId);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cambiar el estado del rol.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async Task CargarAreasAsync(int? areaIdASeleccionar = null, int? rolIdASeleccionar = null)
    {
        var seq = ++_solicitudAreasSeq;
        List<AreaDto> todasAreas;
        using (var scope = _scopeFactory.CreateScope())
        {
            var areaService = scope.ServiceProvider.GetRequiredService<IAreaService>();
            todasAreas = (await areaService.ListarAsync(soloActivas: false)).ToList();
        }

        if (IsDisposed || seq != _solicitudAreasSeq)
            return;

        _todasAreas = todasAreas;
        var visibles = _chkAreasSoloActivas.Checked
            ? _todasAreas.Where(a => a.Activo).ToList()
            : _todasAreas;

        _actualizandoUi = true;
        try
        {
            var comboAreas = _todasAreas
                .Select(a => new AreaComboItem(a.Id, a.Activo ? a.Nombre : $"{a.Nombre} (Inactiva)"))
                .ToList();

            _cmbRolArea.DisplayMember = nameof(AreaComboItem.Nombre);
            _cmbRolArea.ValueMember = nameof(AreaComboItem.Id);
            _cmbRolArea.DataSource = comboAreas;

            _dgvAreas.DataSource = visibles;
            UiTheme.SeleccionarFila<AreaDto>(
                _dgvAreas,
                areaIdASeleccionar.HasValue ? a => a.Id == areaIdASeleccionar.Value : null);
        }
        finally
        {
            _actualizandoUi = false;
        }

        await SincronizarAreaSeleccionadaAsync(rolIdASeleccionar);
    }

    private async Task SincronizarAreaSeleccionadaAsync(int? rolIdASeleccionar = null)
    {
        var area = _dgvAreas.SelectedRows.Count > 0
            ? _dgvAreas.SelectedRows[0].DataBoundItem as AreaDto
            : null;

        _areaSeleccionada = area;
        if (area is null)
        {
            ++_solicitudRolesSeq;
            PrepararNuevaArea(limpiarSeleccionGrilla: false);
            _lblRolesTitulo.Text = "Roles del área";
            _actualizandoUi = true;
            try
            {
                _dgvRoles.DataSource = Array.Empty<RolDto>();
            }
            finally
            {
                _actualizandoUi = false;
            }
            PrepararNuevoRol(limpiarSeleccionGrilla: false);
            return;
        }

        _areaEditandoId = area.Id;
        _lblAreaModo.Text = $"Editando área: {area.Nombre}";
        _txtAreaNombre.Text = area.Nombre;
        UiTheme.AplicarEstiloEstadoBoton(_btnAreaEstado, area.Activo);
        _btnAreaEstado.Enabled = true;

        _lblRolesTitulo.Text = $"Roles de: {area.Nombre}";
        await CargarRolesAreaAsync(area.Id, rolIdASeleccionar);
    }

    private async Task CargarRolesAreaAsync(int areaId, int? rolIdASeleccionar = null)
    {
        var seq = ++_solicitudRolesSeq;
        List<RolDto> roles;
        using (var scope = _scopeFactory.CreateScope())
        {
            var rolService = scope.ServiceProvider.GetRequiredService<IRolService>();
            roles = (await rolService.ListarPorAreaAsync(areaId, soloActivos: _chkRolesSoloActivos.Checked)).ToList();
        }

        if (IsDisposed || seq != _solicitudRolesSeq)
            return;

        _actualizandoUi = true;
        try
        {
            _dgvRoles.DataSource = roles;
            UiTheme.SeleccionarFila<RolDto>(
                _dgvRoles,
                rolIdASeleccionar.HasValue ? r => r.Id == rolIdASeleccionar.Value : null);
        }
        finally
        {
            _actualizandoUi = false;
        }

        SincronizarRolSeleccionado();
    }

    private void SincronizarRolSeleccionado()
    {
        var rol = _dgvRoles.SelectedRows.Count > 0
            ? _dgvRoles.SelectedRows[0].DataBoundItem as RolDto
            : null;

        _rolSeleccionado = rol;
        if (rol is null)
        {
            PrepararNuevoRol(limpiarSeleccionGrilla: false);
            return;
        }

        _rolEditandoId = rol.Id;
        _lblRolModo.Text = $"Editando rol: {rol.Nombre}";
        _txtRolNombre.Text = rol.Nombre;
        _nudRolSueldoBase.Value = Math.Clamp(rol.SueldoBase, _nudRolSueldoBase.Minimum, _nudRolSueldoBase.Maximum);

        if (_todasAreas.Any(a => a.Id == rol.AreaId))
            _cmbRolArea.SelectedValue = rol.AreaId;

        UiTheme.AplicarEstiloEstadoBoton(_btnRolEstado, rol.Activo);
        _btnRolEstado.Enabled = true;
    }

    private void PrepararNuevaArea(bool limpiarSeleccionGrilla = true)
    {
        if (limpiarSeleccionGrilla)
        {
            _actualizandoUi = true;
            try
            {
                _dgvAreas.ClearSelection();
            }
            finally
            {
                _actualizandoUi = false;
            }
        }

        _areaEditandoId = null;
        _lblAreaModo.Text = "Nueva área";
        _txtAreaNombre.Clear();
        _btnAreaEstado.Enabled = false;
        if (limpiarSeleccionGrilla)
            _txtAreaNombre.Focus();
    }

    private void PrepararNuevoRol(bool limpiarSeleccionGrilla = true)
    {
        if (limpiarSeleccionGrilla)
        {
            _actualizandoUi = true;
            try
            {
                _dgvRoles.ClearSelection();
            }
            finally
            {
                _actualizandoUi = false;
            }
        }

        _rolEditandoId = null;
        _rolSeleccionado = null;
        _lblRolModo.Text = "Nuevo rol";
        _txtRolNombre.Clear();
        _nudRolSueldoBase.Value = 0M;

        if (_areaSeleccionada is not null && _todasAreas.Any(a => a.Id == _areaSeleccionada.Id))
            _cmbRolArea.SelectedValue = _areaSeleccionada.Id;

        _btnRolEstado.Enabled = false;
        if (limpiarSeleccionGrilla)
            _txtRolNombre.Focus();
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _btnAreaNuevo.Enabled = !busy;
        _btnAreaGuardar.Enabled = !busy;
        _btnAreaEstado.Enabled = !busy && _areaSeleccionada is not null && _areaEditandoId is not null;
        _btnRolNuevo.Enabled = !busy;
        _btnRolGuardar.Enabled = !busy;
        _btnRolEstado.Enabled = !busy && _rolSeleccionado is not null && _rolEditandoId is not null;
    }
}
