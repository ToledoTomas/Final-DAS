using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista para la administración de conceptos salariales (adicionales y deducciones, globales o individuales).
/// </summary>
public sealed class ConceptosView : UserControl
{
    private sealed record EnumComboItem<TEnum>(TEnum Value, string Label) where TEnum : struct, Enum;

    private readonly IServiceScopeFactory _scopeFactory;

    private CheckBox _chkSoloActivos = null!;
    private DataGridView _dgvConceptos = null!;
    private Label _lblModo = null!;
    private TextBox _txtNombre = null!;
    private ComboBox _cmbTipo = null!;
    private ComboBox _cmbTipoCalculo = null!;
    private Label _lblValor = null!;
    private NumericUpDown _nudValor = null!;
    private CheckBox _chkEsGlobal = null!;
    private Button _btnNuevo = null!;
    private Button _btnGuardar = null!;
    private Button _btnEstado = null!;

    private int? _conceptoEditandoId;
    private bool _conceptoEditandoActivo;
    private bool _actualizandoUi;

    public ConceptosView(IServiceScopeFactory scopeFactory)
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
            "Conceptos Salariales",
            "Configure adicionales y deducciones globales (para toda la nómina) o individuales (asignables por empleado).");

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.NeutralBackground,
            SplitterWidth = 10,
            Size = new Size(1060, 600),
            Panel1MinSize = 440,
            Panel2MinSize = 320,
            SplitterDistance = 630
        };

        split.Panel1.Controls.Add(ConstruirPanelGrilla());
        split.Panel2.Controls.Add(ConstruirPanelFormulario());

        Controls.Add(split);
        Controls.Add(header);

        Load += ConceptosView_Load;
        ResumeLayout(performLayout: false);
    }

    private Control ConstruirPanelGrilla()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiTheme.CardBackground
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblTitulo = UiTheme.CrearTituloSeccion("Catálogo de Conceptos");
        lblTitulo.Margin = new Padding(0);

        _chkSoloActivos = new CheckBox
        {
            Text = "Solo activos",
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextMuted,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 2, 0, 0)
        };
        _chkSoloActivos.CheckedChanged += ChkSoloActivos_CheckedChanged;

        topBar.Controls.Add(lblTitulo, 0, 0);
        topBar.Controls.Add(_chkSoloActivos, 1, 0);

        _dgvConceptos = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvConceptos);
        _dgvConceptos.Columns.Add(UiTheme.CrearColumnaTexto(nameof(ConceptoSalarialDto.Nombre), "Concepto", 30F));
        _dgvConceptos.Columns.Add(UiTheme.CrearColumnaTexto(nameof(ConceptoSalarialDto.Tipo), "Tipo", 16F));
        _dgvConceptos.Columns.Add(UiTheme.CrearColumnaTexto(nameof(ConceptoSalarialDto.TipoCalculo), "Cálculo", 16F));

        var colValor = UiTheme.CrearColumnaTexto(nameof(ConceptoSalarialDto.Valor), "Valor", 16F);
        colValor.DefaultCellStyle = new DataGridViewCellStyle
        {
            Alignment = DataGridViewContentAlignment.MiddleRight
        };
        _dgvConceptos.Columns.Add(colValor);

        _dgvConceptos.Columns.Add(UiTheme.CrearColumnaTexto(nameof(ConceptoSalarialDto.EsGlobal), "Alcance", 12F));
        _dgvConceptos.Columns.Add(UiTheme.CrearColumnaTexto(nameof(ConceptoSalarialDto.Activo), "Estado", 10F));

        _dgvConceptos.CellFormatting += DgvConceptos_CellFormatting;
        _dgvConceptos.SelectionChanged += DgvConceptos_SelectionChanged;

        layout.Controls.Add(topBar, 0, 0);
        layout.Controls.Add(_dgvConceptos, 0, 1);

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
            ColumnCount = 1,
            BackColor = UiTheme.CardBackground
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _lblModo = new Label
        {
            Text = "Nuevo concepto",
            Font = UiTheme.FuenteSubtitulo,
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        };

        _txtNombre = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 120
        };

        _cmbTipo = new ComboBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DisplayMember = nameof(EnumComboItem<TipoConcepto>.Label),
            ValueMember = nameof(EnumComboItem<TipoConcepto>.Value),
            DataSource = new List<EnumComboItem<TipoConcepto>>
            {
                new(TipoConcepto.Adicional, "Adicional"),
                new(TipoConcepto.Deduccion, "Deducción")
            }
        };

        _cmbTipoCalculo = new ComboBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DisplayMember = nameof(EnumComboItem<TipoCalculoConcepto>.Label),
            ValueMember = nameof(EnumComboItem<TipoCalculoConcepto>.Value),
            DataSource = new List<EnumComboItem<TipoCalculoConcepto>>
            {
                new(TipoCalculoConcepto.MontoFijo, "Monto Fijo"),
                new(TipoCalculoConcepto.Porcentaje, "Porcentaje")
            }
        };
        _cmbTipoCalculo.SelectedIndexChanged += (_, _) => ActualizarEtiquetaValor();

        _lblValor = UiTheme.CrearEtiquetaCampo("Valor ($)");

        _nudValor = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            DecimalPlaces = 2,
            Minimum = 0M,
            Maximum = 999_999_999M,
            Increment = 1000M,
            ThousandsSeparator = true,
            TextAlign = HorizontalAlignment.Right
        };

        _chkEsGlobal = new CheckBox
        {
            Text = "Concepto global (se aplica automáticamente a todos los empleados)",
            AutoSize = true,
            MaximumSize = new Size(340, 0),
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextPrimary,
            Margin = new Padding(0, 12, 0, 4)
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 14, 0, 0)
        };

        _btnNuevo = UiTheme.CrearBotonSecundario("Nuevo", 90);
        _btnGuardar = UiTheme.CrearBotonPrimario("Guardar", 100);
        _btnEstado = UiTheme.CrearBotonAdvertencia("Desactivar", 110);
        _btnEstado.Enabled = false;

        _btnNuevo.Click += (_, _) => PrepararNuevoConcepto();
        _btnGuardar.Click += BtnGuardar_Click;
        _btnEstado.Click += BtnEstado_Click;

        botones.Controls.AddRange([_btnNuevo, _btnGuardar, _btnEstado]);

        int row = 0;
        form.Controls.Add(_lblModo, 0, row++);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Nombre del concepto"), 0, row++);
        form.Controls.Add(_txtNombre, 0, row++);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Tipo de concepto"), 0, row++);
        form.Controls.Add(_cmbTipo, 0, row++);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Tipo de cálculo"), 0, row++);
        form.Controls.Add(_cmbTipoCalculo, 0, row++);
        form.Controls.Add(_lblValor, 0, row++);
        form.Controls.Add(_nudValor, 0, row++);
        form.Controls.Add(_chkEsGlobal, 0, row++);
        form.Controls.Add(botones, 0, row);

        card.Controls.Add(form);
        ActualizarEtiquetaValor();
        return card;
    }

    private async void ConceptosView_Load(object? sender, EventArgs e)
    {
        try
        {
            await CargarConceptosAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudieron cargar los conceptos salariales.\n\n{ex.Message}");
        }
    }

    private async void ChkSoloActivos_CheckedChanged(object? sender, EventArgs e)
    {
        try
        {
            await CargarConceptosAsync(_conceptoEditandoId);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al filtrar conceptos.\n\n{ex.Message}");
        }
    }

    private void DgvConceptos_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvConceptos.Rows.Count || e.ColumnIndex < 0)
            return;

        if (_dgvConceptos.Rows[e.RowIndex].DataBoundItem is not ConceptoSalarialDto dto)
            return;

        UiTheme.FormatearEstadoEnGrilla(
            _dgvConceptos,
            e,
            nameof(ConceptoSalarialDto.Activo),
            item => ((ConceptoSalarialDto)item).Activo);

        var prop = _dgvConceptos.Columns[e.ColumnIndex].DataPropertyName;
        switch (prop)
        {
            case nameof(ConceptoSalarialDto.Tipo):
                e.Value = dto.Tipo == TipoConcepto.Adicional ? "Adicional" : "Deducción";
                e.FormattingApplied = true;
                break;

            case nameof(ConceptoSalarialDto.TipoCalculo):
                e.Value = dto.TipoCalculo == TipoCalculoConcepto.MontoFijo ? "Monto Fijo" : "Porcentaje";
                e.FormattingApplied = true;
                break;

            case nameof(ConceptoSalarialDto.Valor):
                e.Value = dto.TipoCalculo == TipoCalculoConcepto.MontoFijo
                    ? UiTheme.FormatearMoneda(dto.Valor)
                    : $"{dto.Valor.ToString("0.##", UiTheme.CulturaArgentina)} %";
                e.FormattingApplied = true;
                break;

            case nameof(ConceptoSalarialDto.EsGlobal):
                e.Value = dto.EsGlobal ? "Global" : "Individual";
                e.FormattingApplied = true;
                break;
        }
    }

    private void DgvConceptos_SelectionChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        SincronizarConceptoSeleccionado();
    }

    private async void BtnGuardar_Click(object? sender, EventArgs e)
    {
        try
        {
            var nombre = _txtNombre.Text.Trim();
            if (string.IsNullOrWhiteSpace(nombre))
            {
                UiTheme.MostrarAdvertencia(this, "Ingrese el nombre del concepto salarial.");
                _txtNombre.Focus();
                return;
            }

            if (_cmbTipo.SelectedValue is not TipoConcepto tipo ||
                _cmbTipoCalculo.SelectedValue is not TipoCalculoConcepto tipoCalculo)
            {
                UiTheme.MostrarAdvertencia(this, "Seleccione tipo y forma de cálculo válidos.");
                return;
            }

            var valor = _nudValor.Value;
            if (valor <= 0M)
            {
                UiTheme.MostrarAdvertencia(this, "El valor del concepto debe ser mayor a cero.");
                _nudValor.Focus();
                return;
            }

            var esGlobal = _chkEsGlobal.Checked;

            SetBusy(true);
            ConceptoSalarialDto? guardado;
            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<IConceptoSalarialService>();
                var res = _conceptoEditandoId is null
                    ? await servicio.CrearAsync(new CrearConceptoDto(nombre, tipo, tipoCalculo, valor, esGlobal))
                    : await servicio.ActualizarAsync(new ActualizarConceptoDto(_conceptoEditandoId.Value, nombre, tipo, tipoCalculo, valor, esGlobal));

                if (IsDisposed)
                    return;

                if (res.IsFailure)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }

                guardado = res.Value;
            }

            await CargarConceptosAsync(guardado?.Id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al guardar el concepto salarial.\n\n{ex.Message}");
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
            if (_conceptoEditandoId is null)
                return;

            var nuevoEstado = !_conceptoEditandoActivo;
            var accion = nuevoEstado ? "activar" : "desactivar";
            if (!UiTheme.Confirmar(this, $"¿Desea {accion} el concepto \"{_txtNombre.Text.Trim()}\"?"))
                return;

            var id = _conceptoEditandoId.Value;
            SetBusy(true);
            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<IConceptoSalarialService>();
                var res = await servicio.CambiarEstadoAsync(id, nuevoEstado);

                if (IsDisposed)
                    return;

                if (res.IsFailure)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }
            }

            await CargarConceptosAsync(id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cambiar el estado del concepto.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async Task CargarConceptosAsync(int? idASeleccionar = null)
    {
        List<ConceptoSalarialDto> conceptos;
        using (var scope = _scopeFactory.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<IConceptoSalarialService>();
            conceptos = (await servicio.ListarAsync(_chkSoloActivos.Checked)).ToList();
        }

        if (IsDisposed)
            return;

        _actualizandoUi = true;
        try
        {
            _dgvConceptos.DataSource = conceptos;
            UiTheme.SeleccionarFila<ConceptoSalarialDto>(
                _dgvConceptos,
                idASeleccionar.HasValue ? c => c.Id == idASeleccionar.Value : null);
        }
        finally
        {
            _actualizandoUi = false;
        }

        SincronizarConceptoSeleccionado();
    }

    private void SincronizarConceptoSeleccionado()
    {
        var dto = _dgvConceptos.SelectedRows.Count > 0
            ? _dgvConceptos.SelectedRows[0].DataBoundItem as ConceptoSalarialDto
            : null;

        if (dto is null)
        {
            PrepararNuevoConcepto(limpiarSeleccionGrilla: false);
            return;
        }

        _conceptoEditandoId = dto.Id;
        _conceptoEditandoActivo = dto.Activo;
        _lblModo.Text = $"Editando concepto: {dto.Nombre}";

        _txtNombre.Text = dto.Nombre;
        _cmbTipo.SelectedValue = dto.Tipo;
        _cmbTipoCalculo.SelectedValue = dto.TipoCalculo;
        _nudValor.Value = Math.Clamp(dto.Valor, _nudValor.Minimum, _nudValor.Maximum);
        _chkEsGlobal.Checked = dto.EsGlobal;
        ActualizarEtiquetaValor();

        UiTheme.AplicarEstiloEstadoBoton(_btnEstado, dto.Activo);
        _btnEstado.Enabled = true;
    }

    private void PrepararNuevoConcepto(bool limpiarSeleccionGrilla = true)
    {
        if (limpiarSeleccionGrilla)
        {
            _actualizandoUi = true;
            try
            {
                _dgvConceptos.ClearSelection();
            }
            finally
            {
                _actualizandoUi = false;
            }
        }

        _conceptoEditandoId = null;
        _conceptoEditandoActivo = true;
        _lblModo.Text = "Nuevo concepto";
        _txtNombre.Clear();
        _cmbTipo.SelectedValue = TipoConcepto.Adicional;
        _cmbTipoCalculo.SelectedValue = TipoCalculoConcepto.MontoFijo;
        _nudValor.Value = 0M;
        _chkEsGlobal.Checked = false;
        _btnEstado.Enabled = false;
        ActualizarEtiquetaValor();

        if (limpiarSeleccionGrilla)
            _txtNombre.Focus();
    }

    private void ActualizarEtiquetaValor()
    {
        var esPorcentaje = _cmbTipoCalculo.SelectedValue is TipoCalculoConcepto.Porcentaje;
        _lblValor.Text = esPorcentaje ? "Valor (%)" : "Valor ($)";
        _nudValor.Increment = esPorcentaje ? 1M : 1000M;
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _btnNuevo.Enabled = !busy;
        _btnGuardar.Enabled = !busy;
        _btnEstado.Enabled = !busy && _conceptoEditandoId is not null;
    }
}
