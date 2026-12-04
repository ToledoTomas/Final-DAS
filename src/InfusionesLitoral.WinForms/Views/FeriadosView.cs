using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista para la administración del calendario de feriados por año.
/// </summary>
public sealed class FeriadosView : UserControl
{
    private readonly IServiceScopeFactory _scopeFactory;

    private NumericUpDown _nudAnio = null!;
    private Label _lblTotalFeriados = null!;
    private DataGridView _dgvFeriados = null!;
    private DateTimePicker _dtpFecha = null!;
    private TextBox _txtDescripcion = null!;
    private Button _btnAgregar = null!;
    private Button _btnEliminar = null!;

    private int _solicitudFeriadosSeq;
    private bool _actualizandoUi;

    public FeriadosView(IServiceScopeFactory scopeFactory)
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
            "Feriados",
            "Administre los días feriados reconocidos para el cómputo de horas trabajadas.");

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.NeutralBackground,
            SplitterWidth = 10,
            Size = new Size(1060, 600),
            Panel1MinSize = 440,
            Panel2MinSize = 320,
            SplitterDistance = 640
        };

        split.Panel1.Controls.Add(ConstruirPanelGrilla());
        split.Panel2.Controls.Add(ConstruirPanelAlta());

        Controls.Add(split);
        Controls.Add(header);

        Load += FeriadosView_Load;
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
            RowCount = 3,
            BackColor = UiTheme.CardBackground
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var topBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 10)
        };

        var lblTitulo = UiTheme.CrearTituloSeccion("Feriados del año:");
        lblTitulo.Margin = new Padding(0, 4, 10, 0);

        _nudAnio = new NumericUpDown
        {
            Font = UiTheme.FuenteNegrita,
            Minimum = 2000,
            Maximum = 2100,
            Value = 2026,
            Width = 90,
            DecimalPlaces = 0,
            ThousandsSeparator = false,
            Margin = new Padding(0, 2, 16, 0)
        };
        _nudAnio.ValueChanged += NudAnio_ValueChanged;

        _btnEliminar = UiTheme.CrearBotonPeligro("Eliminar seleccionado", 170);
        _btnEliminar.Enabled = false;
        _btnEliminar.Margin = new Padding(0);
        _btnEliminar.Click += BtnEliminar_Click;

        topBar.Controls.AddRange([lblTitulo, _nudAnio, _btnEliminar]);

        _dgvFeriados = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvFeriados);

        var colFecha = UiTheme.CrearColumnaTexto(nameof(FeriadoDto.Fecha), "Fecha", 26F);
        colFecha.DefaultCellStyle = new DataGridViewCellStyle
        {
            Alignment = DataGridViewContentAlignment.MiddleCenter
        };
        _dgvFeriados.Columns.Add(colFecha);
        _dgvFeriados.Columns.Add(UiTheme.CrearColumnaTexto(nameof(FeriadoDto.Descripcion), "Descripción", 74F));

        _dgvFeriados.CellFormatting += DgvFeriados_CellFormatting;
        _dgvFeriados.SelectionChanged += (_, _) =>
        {
            if (!_actualizandoUi)
                _btnEliminar.Enabled = _dgvFeriados.SelectedRows.Count > 0;
        };

        _lblTotalFeriados = new Label
        {
            Text = "0 feriados registrados",
            Font = UiTheme.FuentePequena,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        };

        layout.Controls.Add(topBar, 0, 0);
        layout.Controls.Add(_dgvFeriados, 0, 1);
        layout.Controls.Add(_lblTotalFeriados, 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    private Control ConstruirPanelAlta()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = UiTheme.CardBackground
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var lblSub = new Label
        {
            Text = "Agregar feriado",
            Font = UiTheme.FuenteSubtitulo,
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        };

        _dtpFecha = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            Format = DateTimePickerFormat.Short,
            Value = new DateTime(2026, 1, 1)
        };

        _txtDescripcion = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            MaxLength = 150
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 14, 0, 0)
        };

        _btnAgregar = UiTheme.CrearBotonPrimario("Agregar feriado", 140);
        _btnAgregar.Click += BtnAgregar_Click;
        botones.Controls.Add(_btnAgregar);

        int row = 0;
        form.Controls.Add(lblSub, 0, row++);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Fecha"), 0, row++);
        form.Controls.Add(_dtpFecha, 0, row++);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Descripción"), 0, row++);
        form.Controls.Add(_txtDescripcion, 0, row++);
        form.Controls.Add(botones, 0, row);

        card.Controls.Add(form);
        return card;
    }

    private async void FeriadosView_Load(object? sender, EventArgs e)
    {
        try
        {
            await CargarFeriadosAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudieron cargar los feriados.\n\n{ex.Message}");
        }
    }

    private async void NudAnio_ValueChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            SincronizarAnioEnSelectorFecha((int)_nudAnio.Value);
            await CargarFeriadosAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al consultar los feriados del año.\n\n{ex.Message}");
        }
    }

    private void DgvFeriados_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvFeriados.Rows.Count || e.ColumnIndex < 0)
            return;

        if (_dgvFeriados.Columns[e.ColumnIndex].DataPropertyName == nameof(FeriadoDto.Fecha) &&
            e.Value is DateOnly fecha)
        {
            e.Value = fecha.ToString("dd/MM/yyyy", UiTheme.CulturaArgentina);
            e.FormattingApplied = true;
        }
    }

    private async void BtnAgregar_Click(object? sender, EventArgs e)
    {
        try
        {
            var descripcion = _txtDescripcion.Text.Trim();
            if (string.IsNullOrWhiteSpace(descripcion))
            {
                UiTheme.MostrarAdvertencia(this, "Ingrese la descripción del feriado.");
                _txtDescripcion.Focus();
                return;
            }

            var fecha = DateOnly.FromDateTime(_dtpFecha.Value.Date);

            SetBusy(true);
            FeriadoDto? creado;
            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<IFeriadoService>();
                var res = await servicio.CrearAsync(new CrearFeriadoDto(fecha, descripcion));

                if (IsDisposed)
                    return;

                if (res.IsFailure)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }

                creado = res.Value;
            }

            _txtDescripcion.Clear();

            if (creado is not null && creado.Fecha.Year != (int)_nudAnio.Value)
            {
                _actualizandoUi = true;
                try
                {
                    _nudAnio.Value = Math.Clamp(creado.Fecha.Year, _nudAnio.Minimum, _nudAnio.Maximum);
                }
                finally
                {
                    _actualizandoUi = false;
                }
            }

            await CargarFeriadosAsync(creado?.Id);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al agregar el feriado.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async void BtnEliminar_Click(object? sender, EventArgs e)
    {
        try
        {
            if (_dgvFeriados.SelectedRows.Count == 0 ||
                _dgvFeriados.SelectedRows[0].DataBoundItem is not FeriadoDto feriado)
            {
                return;
            }

            var fechaTexto = feriado.Fecha.ToString("dd/MM/yyyy", UiTheme.CulturaArgentina);
            if (!UiTheme.Confirmar(this, $"¿Desea eliminar el feriado del {fechaTexto} ({feriado.Descripcion})?"))
                return;

            SetBusy(true);
            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<IFeriadoService>();
                var res = await servicio.EliminarAsync(feriado.Id);

                if (IsDisposed)
                    return;

                if (res.IsFailure)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }
            }

            await CargarFeriadosAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al eliminar el feriado.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async Task CargarFeriadosAsync(int? idASeleccionar = null)
    {
        var anio = (int)_nudAnio.Value;
        var seq = ++_solicitudFeriadosSeq;
        List<FeriadoDto> feriados;
        using (var scope = _scopeFactory.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<IFeriadoService>();
            feriados = (await servicio.ListarPorAnioAsync(anio)).ToList();
        }

        if (IsDisposed || seq != _solicitudFeriadosSeq)
            return;

        _actualizandoUi = true;
        try
        {
            _dgvFeriados.DataSource = feriados;
            _lblTotalFeriados.Text = feriados.Count == 1
                ? $"1 feriado registrado en {anio}"
                : $"{feriados.Count} feriados registrados en {anio}";

            UiTheme.SeleccionarFila<FeriadoDto>(
                _dgvFeriados,
                idASeleccionar.HasValue ? f => f.Id == idASeleccionar.Value : null);
        }
        finally
        {
            _actualizandoUi = false;
        }

        _btnEliminar.Enabled = _dgvFeriados.SelectedRows.Count > 0;
    }

    private void SincronizarAnioEnSelectorFecha(int anio)
    {
        var actual = _dtpFecha.Value;
        var diaMax = DateTime.DaysInMonth(anio, actual.Month);
        var nuevaFecha = new DateTime(anio, actual.Month, Math.Min(actual.Day, diaMax));
        if (nuevaFecha >= _dtpFecha.MinDate && nuevaFecha <= _dtpFecha.MaxDate)
            _dtpFecha.Value = nuevaFecha;
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _nudAnio.Enabled = !busy;
        _btnAgregar.Enabled = !busy;
        _btnEliminar.Enabled = !busy && _dgvFeriados.SelectedRows.Count > 0;
    }
}
