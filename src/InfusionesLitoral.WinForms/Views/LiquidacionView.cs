using System.ComponentModel;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista para consultar el estado de un período mensual y ejecutar liquidaciones transaccionales por lote.
/// </summary>
public sealed class LiquidacionView : UserControl
{
    private sealed record MesItem(int Numero, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private sealed class EmpleadoLiquidacionRow
    {
        public EmpleadoLiquidacionRow(EstadoEmpleadoPeriodoDto dto, bool seleccionado)
        {
            EmpleadoId = dto.EmpleadoId;
            Legajo = dto.Legajo;
            NombreCompleto = dto.NombreCompleto;
            AreaNombre = dto.AreaNombre;
            RolNombre = dto.RolNombre;
            SueldoBase = dto.SueldoBase;
            YaLiquidado = dto.YaLiquidado;
            CantidadAsistencias = dto.CantidadAsistencias;
            Seleccionado = !dto.YaLiquidado && seleccionado;
        }

        public int EmpleadoId { get; }
        public int Legajo { get; }
        public string NombreCompleto { get; }
        public string AreaNombre { get; }
        public string RolNombre { get; }
        public decimal SueldoBase { get; }
        public bool YaLiquidado { get; }
        public int CantidadAsistencias { get; }
        public string EstadoTexto => YaLiquidado ? "Ya liquidado" : "Pendiente";
        public bool Seleccionado { get; set; }
    }

    private static readonly Color LiquidadoBack = ColorTranslator.FromHtml("#E9F5EE");
    private static readonly Color LiquidadoSelBack = ColorTranslator.FromHtml("#D8F3DC");
    private static readonly Color PendienteBack = ColorTranslator.FromHtml("#FFF4E5");
    private static readonly Color PendienteSelBack = ColorTranslator.FromHtml("#FFE8CC");

    private static readonly string[] NombresMeses =
    [
        "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
        "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"
    ];

    private readonly IServiceScopeFactory _scopeFactory;

    private NumericUpDown _nudAnio = null!;
    private ComboBox _cmbMes = null!;
    private Button _btnConsultarPeriodo = null!;

    private Panel _panelAvisoSinAsistencias = null!;
    private DataGridView _dgvEmpleados = null!;
    private DataGridViewCheckBoxColumn _colSeleccionar = null!;
    private DataGridViewTextBoxColumn _colEstado = null!;

    private Label _lblResumenPeriodo = null!;
    private Button _btnSeleccionarPendientes = null!;
    private Button _btnLimpiarSeleccion = null!;
    private Button _btnProcesarLiquidacion = null!;

    private BindingList<EmpleadoLiquidacionRow> _filas = [];
    private bool _actualizandoUi;
    private bool _eventosPeriodoSuscritos;
    private bool _busy;
    private int _solicitudPeriodoSeq;

    public LiquidacionView(IServiceScopeFactory scopeFactory)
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
            "Liquidación de Sueldos",
            "Consulte los empleados activos del período seleccionado, verifique sus asistencias y procese la liquidación mensual.");

        var barraPeriodo = ConstruirBarraPeriodo();
        _panelAvisoSinAsistencias = ConstruirBannerSinAsistencias();
        var panelGrilla = ConstruirPanelGrilla();

        Controls.Add(panelGrilla);
        Controls.Add(_panelAvisoSinAsistencias);
        Controls.Add(barraPeriodo);
        Controls.Add(header);

        Load += LiquidacionView_Load;
        ResumeLayout(performLayout: false);
    }

    private Control ConstruirBarraPeriodo()
    {
        var card = UiTheme.CrearTarjeta(new Padding(14, 10, 14, 10));
        card.Dock = DockStyle.Top;
        card.AutoSize = true;

        var fila = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = UiTheme.CardBackground,
            Margin = new Padding(0)
        };

        var lblAnio = new Label
        {
            Text = "Año:",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 8, 6, 0)
        };

        _nudAnio = new NumericUpDown
        {
            Font = UiTheme.FuenteNegrita,
            Minimum = 2000,
            Maximum = 2100,
            Value = 2026,
            Width = 86,
            DecimalPlaces = 0,
            ThousandsSeparator = false,
            Margin = new Padding(0, 4, 18, 0)
        };

        var lblMes = new Label
        {
            Text = "Mes:",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 8, 6, 0)
        };

        _cmbMes = new ComboBox
        {
            Font = UiTheme.FuenteNegrita,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 175,
            Margin = new Padding(0, 4, 18, 0),
            DisplayMember = nameof(MesItem.Nombre)
        };

        _btnConsultarPeriodo = UiTheme.CrearBotonPrimario("Consultar período", 155);
        _btnConsultarPeriodo.Margin = new Padding(0);
        _btnConsultarPeriodo.Click += BtnConsultarPeriodo_Click;

        fila.Controls.AddRange([lblAnio, _nudAnio, lblMes, _cmbMes, _btnConsultarPeriodo]);
        card.Controls.Add(fila);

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

    private Panel ConstruirBannerSinAsistencias()
    {
        var banner = new TableLayoutPanel
        {
            BackColor = PendienteBack,
            Padding = new Padding(14, 10, 14, 10),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 1,
            Dock = DockStyle.Top
        };
        banner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        banner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        banner.Paint += (_, e) =>
        {
            if (banner.Width <= 1 || banner.Height <= 1)
                return;

            using var pen = new Pen(UiTheme.Warning, 1F);
            e.Graphics.DrawRectangle(pen, 0, 0, banner.Width - 1, banner.Height - 1);
        };

        var lblMensaje = new Label
        {
            Text = "Atención: no hay asistencias cargadas para este período. Se liquidarán sueldos base y conceptos con demoras y horas extras en $0,00.",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.WarningHover,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };
        banner.Controls.Add(lblMensaje, 0, 0);

        var wrapper = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 10),
            BackColor = UiTheme.NeutralBackground,
            Visible = false
        };
        wrapper.Controls.Add(banner);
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

        var barraSuperior = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = UiTheme.CardBackground
        };
        barraSuperior.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        barraSuperior.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblTitulo = UiTheme.CrearTituloSeccion("Nómina Activa del Período");
        lblTitulo.Margin = new Padding(0, 6, 0, 0);

        // Sin wrap: dentro de una columna AutoSize, un FlowLayoutPanel con wrap informa como ancho preferido
        // el del botón más ancho y oculta "Procesar Liquidación".
        var acciones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        _btnSeleccionarPendientes = UiTheme.CrearBotonSecundario("Seleccionar pendientes", 170);
        _btnSeleccionarPendientes.Margin = new Padding(0, 0, 8, 0);
        _btnSeleccionarPendientes.Click += (_, _) => AplicarSeleccionPendientes(seleccionar: true);

        _btnLimpiarSeleccion = UiTheme.CrearBotonSecundario("Limpiar selección", 140);
        _btnLimpiarSeleccion.Margin = new Padding(0, 0, 8, 0);
        _btnLimpiarSeleccion.Click += (_, _) => AplicarSeleccionPendientes(seleccionar: false);

        _btnProcesarLiquidacion = UiTheme.CrearBotonPrimario("Procesar Liquidación", 175);
        _btnProcesarLiquidacion.Margin = new Padding(0);
        _btnProcesarLiquidacion.Click += BtnProcesarLiquidacion_Click;

        acciones.Controls.AddRange([_btnSeleccionarPendientes, _btnLimpiarSeleccion, _btnProcesarLiquidacion]);

        barraSuperior.Controls.Add(lblTitulo, 0, 0);
        barraSuperior.Controls.Add(acciones, 1, 0);

        _dgvEmpleados = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvEmpleados);
        _dgvEmpleados.ReadOnly = false;
        _dgvEmpleados.EditMode = DataGridViewEditMode.EditOnEnter;

        _colSeleccionar = new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(EmpleadoLiquidacionRow.Seleccionado),
            HeaderText = "Seleccionar",
            FillWeight = 9F,
            ReadOnly = false,
            ThreeState = false,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };

        var colLegajo = UiTheme.CrearColumnaTexto(nameof(EmpleadoLiquidacionRow.Legajo), "Legajo", 9F);
        colLegajo.ReadOnly = true;
        colLegajo.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        var colEmpleado = UiTheme.CrearColumnaTexto(nameof(EmpleadoLiquidacionRow.NombreCompleto), "Empleado", 23F);
        colEmpleado.ReadOnly = true;

        var colArea = UiTheme.CrearColumnaTexto(nameof(EmpleadoLiquidacionRow.AreaNombre), "Área", 16F);
        colArea.ReadOnly = true;

        var colRol = UiTheme.CrearColumnaTexto(nameof(EmpleadoLiquidacionRow.RolNombre), "Rol", 14F);
        colRol.ReadOnly = true;

        var colSueldoBase = UiTheme.CrearColumnaMoneda(nameof(EmpleadoLiquidacionRow.SueldoBase), "Sueldo Base", 14F);
        colSueldoBase.ReadOnly = true;

        var colAsistencias = UiTheme.CrearColumnaTexto(nameof(EmpleadoLiquidacionRow.CantidadAsistencias), "Asistencias en mes", 12F);
        colAsistencias.ReadOnly = true;
        colAsistencias.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        _colEstado = UiTheme.CrearColumnaTexto(nameof(EmpleadoLiquidacionRow.EstadoTexto), "Estado", 13F);
        _colEstado.ReadOnly = true;
        _colEstado.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        _dgvEmpleados.Columns.AddRange(
        [
            _colSeleccionar,
            colLegajo,
            colEmpleado,
            colArea,
            colRol,
            colSueldoBase,
            colAsistencias,
            _colEstado
        ]);

        _dgvEmpleados.DataBindingComplete += DgvEmpleados_DataBindingComplete;
        _dgvEmpleados.CellBeginEdit += DgvEmpleados_CellBeginEdit;
        _dgvEmpleados.CurrentCellDirtyStateChanged += DgvEmpleados_CurrentCellDirtyStateChanged;
        _dgvEmpleados.CellValueChanged += DgvEmpleados_CellValueChanged;
        _dgvEmpleados.CellFormatting += DgvEmpleados_CellFormatting;

        _lblResumenPeriodo = new Label
        {
            Text = "0 empleados activos",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        layout.Controls.Add(barraSuperior, 0, 0);
        layout.Controls.Add(_dgvEmpleados, 0, 1);
        layout.Controls.Add(_lblResumenPeriodo, 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    private async void LiquidacionView_Load(object? sender, EventArgs e)
    {
        try
        {
            _actualizandoUi = true;
            try
            {
                _cmbMes.DisplayMember = nameof(MesItem.Nombre);
                _cmbMes.DataSource = CrearItemsMes();
                _cmbMes.SelectedIndex = 10; // Noviembre (11) por defecto para probar Registros.xlsx de inmediato.
            }
            finally
            {
                _actualizandoUi = false;
            }

            SuscribirEventosPeriodo();
            await ConsultarPeriodoAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudo consultar el período de liquidación.\n\n{ex.Message}");
        }
    }

    private void SuscribirEventosPeriodo()
    {
        if (_eventosPeriodoSuscritos)
            return;

        _nudAnio.ValueChanged += Periodo_Changed;
        _cmbMes.SelectedIndexChanged += Periodo_Changed;
        _eventosPeriodoSuscritos = true;
    }

    private async void Periodo_Changed(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await ConsultarPeriodoAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudo consultar el período seleccionado.\n\n{ex.Message}");
        }
    }

    private async void BtnConsultarPeriodo_Click(object? sender, EventArgs e)
    {
        try
        {
            await ConsultarPeriodoAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudo consultar el período.\n\n{ex.Message}");
        }
    }

    private void DgvEmpleados_DataBindingComplete(object? sender, DataGridViewBindingCompleteEventArgs e)
        => AplicarBloqueoFilasLiquidadas();

    private void DgvEmpleados_CellBeginEdit(object? sender, DataGridViewCellCancelEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvEmpleados.Rows.Count)
            return;

        if (e.ColumnIndex != _colSeleccionar.Index ||
            _dgvEmpleados.Rows[e.RowIndex].DataBoundItem is not EmpleadoLiquidacionRow item ||
            item.YaLiquidado)
        {
            e.Cancel = true;
        }
    }

    private void DgvEmpleados_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        if (_dgvEmpleados.IsCurrentCellDirty &&
            _dgvEmpleados.CurrentCell is DataGridViewCheckBoxCell)
        {
            _dgvEmpleados.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }
    }

    private void DgvEmpleados_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (_actualizandoUi || e.RowIndex < 0 || e.RowIndex >= _dgvEmpleados.Rows.Count)
            return;

        if (e.ColumnIndex == _colSeleccionar.Index &&
            _dgvEmpleados.Rows[e.RowIndex].DataBoundItem is EmpleadoLiquidacionRow item)
        {
            if (item.YaLiquidado && item.Seleccionado)
            {
                _actualizandoUi = true;
                try
                {
                    item.Seleccionado = false;
                    _dgvEmpleados.InvalidateRow(e.RowIndex);
                }
                finally
                {
                    _actualizandoUi = false;
                }
            }

            ActualizarResumenYBotones();
        }
    }

    private void DgvEmpleados_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvEmpleados.Rows.Count || e.ColumnIndex < 0)
            return;

        if (_dgvEmpleados.Rows[e.RowIndex].DataBoundItem is not EmpleadoLiquidacionRow item || e.CellStyle is null)
            return;

        if (e.ColumnIndex == _colEstado.Index)
        {
            e.CellStyle.Font = UiTheme.FuenteNegrita;
            if (item.YaLiquidado)
            {
                e.CellStyle.ForeColor = UiTheme.Primary;
                e.CellStyle.BackColor = LiquidadoBack;
                e.CellStyle.SelectionForeColor = UiTheme.Primary;
                e.CellStyle.SelectionBackColor = LiquidadoSelBack;
            }
            else
            {
                e.CellStyle.ForeColor = UiTheme.WarningHover;
                e.CellStyle.BackColor = PendienteBack;
                e.CellStyle.SelectionForeColor = UiTheme.WarningHover;
                e.CellStyle.SelectionBackColor = PendienteSelBack;
            }
            return;
        }

        if (item.YaLiquidado)
            e.CellStyle.ForeColor = UiTheme.InactiveRowFore;
    }

    private async void BtnProcesarLiquidacion_Click(object? sender, EventArgs e)
    {
        try
        {
            _dgvEmpleados.EndEdit();

            var seleccionadas = _filas
                .Where(f => f.Seleccionado && !f.YaLiquidado)
                .ToList();

            if (seleccionadas.Count == 0)
            {
                UiTheme.MostrarAdvertencia(this, "Seleccione al menos un empleado en estado Pendiente para liquidar.");
                return;
            }

            var anio = (int)_nudAnio.Value;
            var mes = ObtenerMesSeleccionado();
            var nombreMes = NombresMeses[mes - 1];
            var totalAsistencias = seleccionadas.Sum(f => f.CantidadAsistencias);

            var notaAsistencias = totalAsistencias == 0
                ? "\n\nNota: no hay asistencias registradas para los empleados seleccionados en este período; las horas extras y demoras se calcularán en $0,00."
                : string.Empty;

            if (!UiTheme.Confirmar(
                    this,
                    $"¿Confirma procesar la liquidación de {seleccionadas.Count} empleado(s) para {nombreMes} {anio}?{notaAsistencias}",
                    "Confirmar liquidación"))
            {
                return;
            }

            SetBusy(true);
            ResultadoLiquidacionLoteDto? resultado;
            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<ILiquidacionService>();
                var res = await servicio.ProcesarLiquidacionAsync(
                    new ProcesarLiquidacionRequestDto(anio, mes, seleccionadas.Select(f => f.EmpleadoId).ToList()));

                if (IsDisposed)
                    return;

                if (res.IsFailure || res.Value is null)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }

                resultado = res.Value;
            }

            await ConsultarPeriodoAsync();
            if (IsDisposed)
                return;

            var totalNetoLote = resultado.Liquidaciones.Sum(l => l.SueldoNeto);
            var hayNegativos = resultado.Liquidaciones.Any(l => l.SueldoNeto < 0m);
            var mensaje =
                $"Se procesaron {resultado.CantidadLiquidadas} liquidación(es) para {nombreMes} {anio}.\n" +
                $"Total neto del lote: {UiTheme.FormatearMoneda(totalNetoLote)}";

            if (resultado.Advertencias.Count > 0)
                mensaje += $"\n\nAdvertencias:\n- {string.Join("\n- ", resultado.Advertencias)}";

            if (hayNegativos)
                mensaje += "\n\nAtención: uno o más recibos arrojaron sueldo neto negativo (revíselos en Recibos y Netos).";

            if (resultado.Advertencias.Count > 0 || hayNegativos)
                UiTheme.MostrarAdvertencia(this, mensaje, "Liquidación procesada con observaciones");
            else
                UiTheme.MostrarExito(this, mensaje, "Liquidación procesada");
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al procesar la liquidación.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async Task ConsultarPeriodoAsync()
    {
        var anio = (int)_nudAnio.Value;
        var mes = ObtenerMesSeleccionado();
        var seq = ++_solicitudPeriodoSeq;

        IReadOnlyList<EstadoEmpleadoPeriodoDto> estado;
        using (var scope = _scopeFactory.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ILiquidacionService>();
            estado = await servicio.ObtenerEstadoPeriodoAsync(anio, mes);
        }

        if (IsDisposed || seq != _solicitudPeriodoSeq)
            return;

        var filas = estado
            .Select(dto => new EmpleadoLiquidacionRow(dto, seleccionado: !dto.YaLiquidado))
            .ToList();

        _actualizandoUi = true;
        try
        {
            _filas = new BindingList<EmpleadoLiquidacionRow>(filas);
            _dgvEmpleados.DataSource = _filas;
            AplicarBloqueoFilasLiquidadas();
        }
        finally
        {
            _actualizandoUi = false;
        }

        _panelAvisoSinAsistencias.Visible = filas.Count > 0 && filas.Sum(f => f.CantidadAsistencias) == 0;
        ActualizarResumenYBotones();
    }

    private void AplicarSeleccionPendientes(bool seleccionar)
    {
        _dgvEmpleados.EndEdit();
        _actualizandoUi = true;
        try
        {
            foreach (var fila in _filas)
                fila.Seleccionado = !fila.YaLiquidado && seleccionar;

            _dgvEmpleados.Refresh();
        }
        finally
        {
            _actualizandoUi = false;
        }

        ActualizarResumenYBotones();
    }

    private void AplicarBloqueoFilasLiquidadas()
    {
        foreach (DataGridViewRow row in _dgvEmpleados.Rows)
        {
            if (row.DataBoundItem is EmpleadoLiquidacionRow item)
                row.Cells[_colSeleccionar.Index].ReadOnly = item.YaLiquidado;
        }
    }

    private void ActualizarResumenYBotones()
    {
        var total = _filas.Count;
        var liquidados = _filas.Count(f => f.YaLiquidado);
        var pendientes = total - liquidados;
        var seleccionados = _filas.Count(f => f.Seleccionado && !f.YaLiquidado);

        _lblResumenPeriodo.Text =
            $"Empleados activos: {total}  ·  Pendientes: {pendientes}  ·  Ya liquidados: {liquidados}  ·  Seleccionados: {seleccionados}";

        _btnSeleccionarPendientes.Enabled = !_busy && pendientes > 0;
        _btnLimpiarSeleccion.Enabled = !_busy && seleccionados > 0;
        _btnProcesarLiquidacion.Enabled = !_busy && seleccionados > 0;
    }

    private int ObtenerMesSeleccionado()
        => _cmbMes.SelectedItem is MesItem mes ? mes.Numero : 11;

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UseWaitCursor = busy;
        _nudAnio.Enabled = !busy;
        _cmbMes.Enabled = !busy;
        _btnConsultarPeriodo.Enabled = !busy;
        _dgvEmpleados.Enabled = !busy;
        ActualizarResumenYBotones();
    }

    private static List<MesItem> CrearItemsMes()
    {
        var items = new List<MesItem>(12);
        for (int i = 0; i < NombresMeses.Length; i++)
            items.Add(new MesItem(i + 1, $"{i + 1:D2} - {NombresMeses[i]}"));
        return items;
    }
}
