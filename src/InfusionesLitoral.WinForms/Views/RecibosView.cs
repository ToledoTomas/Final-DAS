using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.Domain.Enums;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista para consultar recibos de sueldo emitidos, visualizar su total neto y detalle línea por línea, y anular liquidaciones.
/// </summary>
public sealed class RecibosView : UserControl
{
    private sealed record FiltroMesItem(int? Mes, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private sealed record FiltroEmpleadoItem(int? Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private static readonly Color NegativoBack = ColorTranslator.FromHtml("#FDECEC");
    private static readonly Color NegativoSelBack = ColorTranslator.FromHtml("#F8D7DA");

    private static readonly string[] NombresMeses =
    [
        "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
        "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"
    ];

    private readonly IServiceScopeFactory _scopeFactory;

    private CheckBox _chkTodosAnios = null!;
    private NumericUpDown _nudAnio = null!;
    private ComboBox _cmbMes = null!;
    private ComboBox _cmbEmpleado = null!;
    private Button _btnBuscar = null!;
    private Button _btnLimpiar = null!;

    private DataGridView _dgvLiquidaciones = null!;
    private DataGridViewTextBoxColumn _colPeriodo = null!;
    private DataGridViewTextBoxColumn _colSueldoNeto = null!;

    private Label _lblCantidadRecibos = null!;
    private Label _lblAvisoNegativos = null!;
    private Label _lblTotalNetoPagar = null!;
    private Button _btnAnular = null!;

    private Panel _panelDetalleNegativo = null!;
    private Label _lblDetalleNegativoTexto = null!;
    private Label _lblDetEmpleado = null!;
    private Label _lblDetDni = null!;
    private Label _lblDetLegajo = null!;
    private Label _lblDetPuesto = null!;
    private Label _lblDetPeriodo = null!;
    private Label _lblDetFechaLiquidacion = null!;
    private Label _lblDetSueldoNeto = null!;
    private DataGridView _dgvDetalle = null!;

    private bool _actualizandoUi;
    private bool _eventosFiltroSuscritos;
    private bool _busy;
    private int _solicitudListaSeq;
    private int _solicitudDetalleSeq;

    public RecibosView(IServiceScopeFactory scopeFactory)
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
            "Recibos y Sueldos Netos",
            "Consulte las liquidaciones emitidas por período o empleado, inspeccione el detalle de cada recibo y verifique el total neto a pagar.");

        var filtrosCard = ConstruirBarraFiltros();

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            BackColor = UiTheme.NeutralBackground,
            SplitterWidth = 10,
            Size = new Size(1060, 520),
            Panel1MinSize = 180,
            Panel2MinSize = 190,
            SplitterDistance = 260
        };

        split.Panel1.Controls.Add(ConstruirPanelLiquidaciones());
        split.Panel2.Controls.Add(ConstruirPanelDetalle());

        Controls.Add(split);
        Controls.Add(filtrosCard);
        Controls.Add(header);

        Load += RecibosView_Load;
        ResumeLayout(performLayout: false);
    }

    private Control ConstruirBarraFiltros()
    {
        var card = UiTheme.CrearTarjeta(new Padding(12, 10, 12, 10));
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

        var lblAnio = CrearEtiquetaInline("Año:");
        _chkTodosAnios = new CheckBox
        {
            Text = "Todos",
            Checked = false,
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextPrimary,
            Margin = new Padding(0, 7, 6, 0)
        };

        _nudAnio = new NumericUpDown
        {
            Font = UiTheme.FuenteNormal,
            Minimum = 2000,
            Maximum = 2100,
            Value = 2026,
            Width = 78,
            DecimalPlaces = 0,
            ThousandsSeparator = false,
            Margin = new Padding(0, 4, 14, 0)
        };

        var lblMes = CrearEtiquetaInline("Mes:");
        _cmbMes = new ComboBox
        {
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 155,
            Margin = new Padding(0, 4, 14, 0),
            DisplayMember = nameof(FiltroMesItem.Nombre)
        };

        var lblEmpleado = CrearEtiquetaInline("Empleado:");
        _cmbEmpleado = new ComboBox
        {
            Font = UiTheme.FuenteNormal,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 245,
            Margin = new Padding(0, 4, 14, 0),
            DisplayMember = nameof(FiltroEmpleadoItem.Nombre)
        };

        _btnBuscar = UiTheme.CrearBotonPrimario("Buscar", 92);
        _btnBuscar.Margin = new Padding(0, 0, 8, 0);
        _btnBuscar.Click += Filtro_Changed;

        _btnLimpiar = UiTheme.CrearBotonSecundario("Limpiar", 88);
        _btnLimpiar.Margin = new Padding(0);
        _btnLimpiar.Click += BtnLimpiar_Click;

        fila.Controls.AddRange(
        [
            lblAnio, _chkTodosAnios, _nudAnio,
            lblMes, _cmbMes,
            lblEmpleado, _cmbEmpleado,
            _btnBuscar, _btnLimpiar
        ]);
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

    private Control ConstruirPanelLiquidaciones()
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

        var lblTitulo = UiTheme.CrearTituloSeccion("Liquidaciones Emitidas");
        lblTitulo.Margin = new Padding(0, 0, 0, 6);

        _dgvLiquidaciones = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvLiquidaciones);

        _colPeriodo = UiTheme.CrearColumnaTexto(nameof(LiquidacionResumenDto.Mes), "Período", 8F);
        _colPeriodo.MinimumWidth = 65;
        _colPeriodo.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        var colLegajo = UiTheme.CrearColumnaTexto(nameof(LiquidacionResumenDto.Legajo), "Legajo", 7F);
        colLegajo.MinimumWidth = 58;
        colLegajo.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        var colEmpleado = UiTheme.CrearColumnaTexto(nameof(LiquidacionResumenDto.EmpleadoNombreCompleto), "Empleado", 17F);
        colEmpleado.MinimumWidth = 120;
        var colArea = UiTheme.CrearColumnaTexto(nameof(LiquidacionResumenDto.AreaNombre), "Área", 11F);
        colArea.MinimumWidth = 85;
        var colRol = UiTheme.CrearColumnaTexto(nameof(LiquidacionResumenDto.RolNombre), "Rol", 10F);
        colRol.MinimumWidth = 80;

        var colSueldoBase = UiTheme.CrearColumnaMoneda(nameof(LiquidacionResumenDto.SueldoBase), "Sueldo Base", 11F);
        colSueldoBase.MinimumWidth = 92;
        var colAdicionales = UiTheme.CrearColumnaMoneda(nameof(LiquidacionResumenDto.TotalAdicionales), "Adicionales", 10F);
        colAdicionales.MinimumWidth = 85;
        var colHorasExtras = UiTheme.CrearColumnaMoneda(nameof(LiquidacionResumenDto.TotalHorasExtras), "Horas Extras", 10F);
        colHorasExtras.MinimumWidth = 88;
        var colDeducciones = UiTheme.CrearColumnaMoneda(nameof(LiquidacionResumenDto.TotalDeducciones), "Deducciones", 10F);
        colDeducciones.MinimumWidth = 88;
        var colDemoras = UiTheme.CrearColumnaMoneda(nameof(LiquidacionResumenDto.TotalDescuentosDemoras), "Demoras", 9F);
        colDemoras.MinimumWidth = 78;

        _colSueldoNeto = UiTheme.CrearColumnaMoneda(nameof(LiquidacionResumenDto.SueldoNeto), "Sueldo Neto", 12F);
        _colSueldoNeto.MinimumWidth = 98;
        _colSueldoNeto.DefaultCellStyle.Font = UiTheme.FuenteNegrita;

        _dgvLiquidaciones.Columns.AddRange(
        [
            _colPeriodo,
            colLegajo,
            colEmpleado,
            colArea,
            colRol,
            colSueldoBase,
            colAdicionales,
            colHorasExtras,
            colDeducciones,
            colDemoras,
            _colSueldoNeto
        ]);

        _dgvLiquidaciones.CellFormatting += DgvLiquidaciones_CellFormatting;
        _dgvLiquidaciones.SelectionChanged += DgvLiquidaciones_SelectionChanged;

        var barraTotales = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.NeutralBackground,
            Padding = new Padding(12, 8, 12, 8),
            Margin = new Padding(0, 8, 0, 0)
        };
        barraTotales.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        barraTotales.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var infoIzquierda = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 12, 0)
        };

        _lblTotalNetoPagar = new Label
        {
            Text = $"Total Neto a Pagar del período: {UiTheme.FormatearMoneda(0m)}",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 0, 18, 0)
        };

        _lblCantidadRecibos = new Label
        {
            Text = "0 recibos",
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 3, 14, 0)
        };

        _lblAvisoNegativos = new Label
        {
            Text = "Hay recibos con sueldo neto negativo",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.Danger,
            AutoSize = true,
            Visible = false,
            Margin = new Padding(0, 3, 0, 0)
        };

        infoIzquierda.Controls.AddRange([_lblTotalNetoPagar, _lblCantidadRecibos, _lblAvisoNegativos]);

        _btnAnular = UiTheme.CrearBotonPeligro("Anular Liquidación", 165);
        _btnAnular.Enabled = false;
        _btnAnular.Anchor = AnchorStyles.Right;
        _btnAnular.Margin = new Padding(0);
        _btnAnular.Click += BtnAnular_Click;

        barraTotales.Controls.Add(infoIzquierda, 0, 0);
        barraTotales.Controls.Add(_btnAnular, 1, 0);

        layout.Controls.Add(lblTitulo, 0, 0);
        layout.Controls.Add(_dgvLiquidaciones, 0, 1);
        layout.Controls.Add(barraTotales, 0, 2);

        card.Controls.Add(layout);
        return card;
    }

    private Control ConstruirPanelDetalle()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = UiTheme.CardBackground
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblTitulo = UiTheme.CrearTituloSeccion("Detalle del Recibo Seleccionado");
        lblTitulo.Margin = new Padding(0, 0, 0, 6);

        var cabecera = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 2,
            BackColor = UiTheme.NeutralBackground,
            Padding = new Padding(10, 8, 10, 8),
            Margin = new Padding(0, 0, 0, 6)
        };
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        cabecera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));

        _lblDetEmpleado = CrearEtiquetaCabecera("Empleado: —");
        _lblDetLegajo = CrearEtiquetaCabecera("Legajo: —");
        _lblDetDni = CrearEtiquetaCabecera("DNI: —");
        _lblDetPeriodo = CrearEtiquetaCabecera("Período: —");
        _lblDetPuesto = CrearEtiquetaCabecera("Área / Rol: —");
        _lblDetFechaLiquidacion = CrearEtiquetaCabecera("Fecha liquidación: —");
        _lblDetSueldoNeto = new Label
        {
            Text = "Sueldo Neto: —",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.Primary,
            AutoSize = true,
            Margin = new Padding(0, 2, 8, 2)
        };

        cabecera.Controls.Add(_lblDetEmpleado, 0, 0);
        cabecera.Controls.Add(_lblDetLegajo, 1, 0);
        cabecera.Controls.Add(_lblDetDni, 2, 0);
        cabecera.Controls.Add(_lblDetPeriodo, 3, 0);

        cabecera.Controls.Add(_lblDetPuesto, 0, 1);
        cabecera.SetColumnSpan(_lblDetPuesto, 2);
        cabecera.Controls.Add(_lblDetFechaLiquidacion, 2, 1);
        cabecera.Controls.Add(_lblDetSueldoNeto, 3, 1);

        _panelDetalleNegativo = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 1,
            BackColor = NegativoBack,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 0, 0, 6),
            Visible = false
        };
        ((TableLayoutPanel)_panelDetalleNegativo).ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        ((TableLayoutPanel)_panelDetalleNegativo).RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _panelDetalleNegativo.Paint += (_, e) =>
        {
            if (_panelDetalleNegativo.Width <= 1 || _panelDetalleNegativo.Height <= 1)
                return;

            using var pen = new Pen(UiTheme.Danger, 1F);
            e.Graphics.DrawRectangle(pen, 0, 0, _panelDetalleNegativo.Width - 1, _panelDetalleNegativo.Height - 1);
        };

        _lblDetalleNegativoTexto = new Label
        {
            Text = "Atención: el sueldo neto calculado para este recibo es negativo.",
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.Danger,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };
        ((TableLayoutPanel)_panelDetalleNegativo).Controls.Add(_lblDetalleNegativoTexto, 0, 0);

        _dgvDetalle = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvDetalle);

        var colCategoria = UiTheme.CrearColumnaTexto(nameof(LiquidacionDetalleLineaDto.Categoria), "Categoría", 20F);
        var colDescripcion = UiTheme.CrearColumnaTexto(nameof(LiquidacionDetalleLineaDto.Descripcion), "Descripción", 36F);

        var colCantidad = UiTheme.CrearColumnaTexto(nameof(LiquidacionDetalleLineaDto.Cantidad), "Cantidad", 12F);
        colCantidad.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight };

        var colValorUnitario = UiTheme.CrearColumnaTexto(nameof(LiquidacionDetalleLineaDto.ValorUnitario), "Valor Unitario", 16F);
        colValorUnitario.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight };

        var colImporte = UiTheme.CrearColumnaMoneda(nameof(LiquidacionDetalleLineaDto.Importe), "Importe", 16F);
        colImporte.DefaultCellStyle.Font = UiTheme.FuenteNegrita;

        _dgvDetalle.Columns.AddRange([colCategoria, colDescripcion, colCantidad, colValorUnitario, colImporte]);
        _dgvDetalle.CellFormatting += DgvDetalle_CellFormatting;

        layout.Controls.Add(lblTitulo, 0, 0);
        layout.Controls.Add(cabecera, 0, 1);
        layout.Controls.Add(_panelDetalleNegativo, 0, 2);
        layout.Controls.Add(_dgvDetalle, 0, 3);

        card.Controls.Add(layout);
        return card;
    }

    private async void RecibosView_Load(object? sender, EventArgs e)
    {
        try
        {
            _actualizandoUi = true;
            try
            {
                _cmbMes.DisplayMember = nameof(FiltroMesItem.Nombre);
                _cmbMes.DataSource = CrearItemsMes();
                _cmbMes.SelectedIndex = 0;

                _cmbEmpleado.DisplayMember = nameof(FiltroEmpleadoItem.Nombre);
                _cmbEmpleado.DataSource = new List<FiltroEmpleadoItem> { new(null, "Todos los empleados") };
                _cmbEmpleado.SelectedIndex = 0;
            }
            finally
            {
                _actualizandoUi = false;
            }

            SuscribirEventosFiltro();

            await CargarEmpleadosFiltroAsync();
            if (IsDisposed)
                return;

            await CargarLiquidacionesAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudieron cargar los recibos.\n\n{ex.Message}");
        }
    }

    private void SuscribirEventosFiltro()
    {
        if (_eventosFiltroSuscritos)
            return;

        _chkTodosAnios.CheckedChanged += ChkTodosAnios_CheckedChanged;
        _nudAnio.ValueChanged += Filtro_Changed;
        _cmbMes.SelectedIndexChanged += Filtro_Changed;
        _cmbEmpleado.SelectedIndexChanged += Filtro_Changed;
        _eventosFiltroSuscritos = true;
    }

    private async void ChkTodosAnios_CheckedChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        _nudAnio.Enabled = !_chkTodosAnios.Checked;

        try
        {
            await CargarLiquidacionesAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al consultar liquidaciones.\n\n{ex.Message}");
        }
    }

    private async void Filtro_Changed(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await CargarLiquidacionesAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al filtrar recibos.\n\n{ex.Message}");
        }
    }

    private async void BtnLimpiar_Click(object? sender, EventArgs e)
    {
        try
        {
            _actualizandoUi = true;
            try
            {
                _chkTodosAnios.Checked = false;
                _nudAnio.Value = 2026;
                _nudAnio.Enabled = true;
                _cmbMes.SelectedIndex = 0;
                if (_cmbEmpleado.Items.Count > 0)
                    _cmbEmpleado.SelectedIndex = 0;
            }
            finally
            {
                _actualizandoUi = false;
            }

            await CargarLiquidacionesAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al restablecer los filtros.\n\n{ex.Message}");
        }
    }

    private async void DgvLiquidaciones_SelectionChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await SincronizarDetalleSeleccionadoAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al cargar el detalle del recibo.\n\n{ex.Message}");
        }
    }

    private void DgvLiquidaciones_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvLiquidaciones.Rows.Count || e.ColumnIndex < 0)
            return;

        if (_dgvLiquidaciones.Rows[e.RowIndex].DataBoundItem is not LiquidacionResumenDto dto)
            return;

        if (dto.SueldoNeto < 0m && e.CellStyle is not null)
        {
            e.CellStyle.BackColor = NegativoBack;
            e.CellStyle.ForeColor = UiTheme.Danger;
            e.CellStyle.SelectionBackColor = NegativoSelBack;
            e.CellStyle.SelectionForeColor = UiTheme.Danger;
        }

        if (e.ColumnIndex == _colPeriodo.Index)
        {
            e.Value = $"{dto.Mes:D2}/{dto.Anio}";
            e.FormattingApplied = true;
        }
    }

    private void DgvDetalle_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvDetalle.Rows.Count || e.ColumnIndex < 0)
            return;

        if (_dgvDetalle.Rows[e.RowIndex].DataBoundItem is not LiquidacionDetalleLineaDto linea)
            return;

        var prop = _dgvDetalle.Columns[e.ColumnIndex].DataPropertyName;
        switch (prop)
        {
            case nameof(LiquidacionDetalleLineaDto.Categoria):
                e.Value = FormatearCategoria(linea.Categoria);
                e.FormattingApplied = true;
                break;

            case nameof(LiquidacionDetalleLineaDto.Cantidad):
                e.Value = linea.Cantidad.HasValue
                    ? linea.Cantidad.Value.ToString("0.##", UiTheme.CulturaArgentina)
                    : "—";
                e.FormattingApplied = true;
                break;

            case nameof(LiquidacionDetalleLineaDto.ValorUnitario):
                e.Value = linea.ValorUnitario.HasValue
                    ? UiTheme.FormatearMoneda(linea.ValorUnitario.Value)
                    : "—";
                e.FormattingApplied = true;
                break;

            case nameof(LiquidacionDetalleLineaDto.Importe):
                if (e.CellStyle is not null)
                {
                    if (linea.Categoria is CategoriaDetalleLiquidacion.Deduccion or CategoriaDetalleLiquidacion.DescuentoDemora)
                        e.CellStyle.ForeColor = UiTheme.Danger;
                    else if (linea.Categoria is CategoriaDetalleLiquidacion.Adicional or CategoriaDetalleLiquidacion.HorasExtras50 or CategoriaDetalleLiquidacion.HorasExtras100)
                        e.CellStyle.ForeColor = UiTheme.Primary;
                }
                break;
        }
    }

    private async void BtnAnular_Click(object? sender, EventArgs e)
    {
        try
        {
            if (_dgvLiquidaciones.SelectedRows.Count == 0 ||
                _dgvLiquidaciones.SelectedRows[0].DataBoundItem is not LiquidacionResumenDto dto)
            {
                return;
            }

            if (!UiTheme.Confirmar(
                    this,
                    $"¿Confirma anular la liquidación de {dto.EmpleadoNombreCompleto} (Legajo {dto.Legajo}) " +
                    $"correspondiente al período {dto.Mes:D2}/{dto.Anio}?\n\n" +
                    "Esta acción eliminará el recibo emitido y permitirá volver a liquidar el período para este empleado.",
                    "Confirmar anulación"))
            {
                return;
            }

            SetBusy(true);
            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<ILiquidacionService>();
                var res = await servicio.AnularLiquidacionAsync(dto.Id);

                if (IsDisposed)
                    return;

                if (res.IsFailure)
                {
                    UiTheme.MostrarError(this, res.Error);
                    return;
                }
            }

            await CargarLiquidacionesAsync();
            if (IsDisposed)
                return;

            UiTheme.MostrarExito(this, "La liquidación fue anulada correctamente.");
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al anular la liquidación.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async Task CargarEmpleadosFiltroAsync()
    {
        var empleadoSeleccionadoId = _cmbEmpleado.SelectedItem is FiltroEmpleadoItem actual ? actual.Id : null;

        List<EmpleadoDto> empleados;
        using (var scope = _scopeFactory.CreateScope())
        {
            var empleadoService = scope.ServiceProvider.GetRequiredService<IEmpleadoService>();
            empleados = (await empleadoService.ListarAsync(soloActivos: false)).ToList();
        }

        if (IsDisposed)
            return;

        var items = new List<FiltroEmpleadoItem> { new(null, "Todos los empleados") };
        items.AddRange(empleados
            .OrderBy(e => e.Legajo)
            .Select(e => new FiltroEmpleadoItem(e.Id, $"{e.Legajo} - {e.NombreCompleto}")));

        _actualizandoUi = true;
        try
        {
            _cmbEmpleado.DisplayMember = nameof(FiltroEmpleadoItem.Nombre);
            _cmbEmpleado.DataSource = items;

            var indice = empleadoSeleccionadoId.HasValue
                ? items.FindIndex(i => i.Id == empleadoSeleccionadoId.Value)
                : 0;
            _cmbEmpleado.SelectedIndex = indice >= 0 ? indice : 0;
        }
        finally
        {
            _actualizandoUi = false;
        }
    }

    private async Task CargarLiquidacionesAsync()
    {
        int? anio = _chkTodosAnios.Checked ? null : (int)_nudAnio.Value;
        int? mes = _cmbMes.SelectedItem is FiltroMesItem mesItem ? mesItem.Mes : null;
        int? empleadoId = _cmbEmpleado.SelectedItem is FiltroEmpleadoItem empItem ? empItem.Id : null;

        var seq = ++_solicitudListaSeq;
        List<LiquidacionResumenDto> liquidaciones;
        using (var scope = _scopeFactory.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ILiquidacionService>();
            liquidaciones = (await servicio.ListarLiquidacionesAsync(anio, mes, empleadoId)).ToList();
        }

        if (IsDisposed || seq != _solicitudListaSeq)
            return;

        var totalNeto = liquidaciones.Sum(l => l.SueldoNeto);
        var hayNegativos = liquidaciones.Any(l => l.SueldoNeto < 0m);

        _actualizandoUi = true;
        try
        {
            _dgvLiquidaciones.DataSource = liquidaciones;
            UiTheme.SeleccionarFila<LiquidacionResumenDto>(_dgvLiquidaciones);

            _lblTotalNetoPagar.Text = $"Total Neto a Pagar del período: {UiTheme.FormatearMoneda(totalNeto)}";
            _lblTotalNetoPagar.ForeColor = totalNeto < 0m ? UiTheme.Danger : UiTheme.Primary;
            _lblCantidadRecibos.Text = liquidaciones.Count == 1
                ? "1 recibo emitido"
                : $"{liquidaciones.Count} recibos emitidos";
            _lblAvisoNegativos.Visible = hayNegativos;
        }
        finally
        {
            _actualizandoUi = false;
        }

        await SincronizarDetalleSeleccionadoAsync();
    }

    private async Task SincronizarDetalleSeleccionadoAsync()
    {
        var seleccionado = _dgvLiquidaciones.SelectedRows.Count > 0
            ? _dgvLiquidaciones.SelectedRows[0].DataBoundItem as LiquidacionResumenDto
            : null;

        _btnAnular.Enabled = !_busy && seleccionado is not null;

        if (seleccionado is null)
        {
            _solicitudDetalleSeq++;
            LimpiarDetalle();
            return;
        }

        var seq = ++_solicitudDetalleSeq;
        LiquidacionDetalleCompletoDto? detalle;
        using (var scope = _scopeFactory.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ILiquidacionService>();
            var res = await servicio.ObtenerDetalleAsync(seleccionado.Id);
            if (IsDisposed || seq != _solicitudDetalleSeq)
                return;

            if (res.IsFailure || res.Value is null)
            {
                LimpiarDetalle();
                UiTheme.MostrarError(this, res.Error);
                return;
            }

            detalle = res.Value;
        }

        MostrarDetalle(detalle);
    }

    private void MostrarDetalle(LiquidacionDetalleCompletoDto detalle)
    {
        _lblDetEmpleado.Text = $"Empleado: {detalle.EmpleadoNombreCompleto}";
        _lblDetLegajo.Text = $"Legajo: {detalle.Legajo}";
        _lblDetDni.Text = $"DNI: {detalle.Dni}";
        _lblDetPeriodo.Text = $"Período: {detalle.Mes:D2}/{detalle.Anio}";
        _lblDetPuesto.Text = $"Área / Rol: {detalle.AreaNombre} — {detalle.RolNombre}";
        _lblDetFechaLiquidacion.Text = $"Fecha liquidación: {detalle.FechaLiquidacion.ToString("dd/MM/yyyy HH:mm", UiTheme.CulturaArgentina)}";
        _lblDetSueldoNeto.Text = $"Sueldo Neto: {UiTheme.FormatearMoneda(detalle.SueldoNeto)}";
        _lblDetSueldoNeto.ForeColor = detalle.SueldoNeto < 0m ? UiTheme.Danger : UiTheme.Primary;

        if (detalle.SueldoNeto < 0m)
        {
            _lblDetalleNegativoTexto.Text =
                $"ATENCIÓN: El sueldo neto calculado resulta negativo ({UiTheme.FormatearMoneda(detalle.SueldoNeto)}).";
            _panelDetalleNegativo.Visible = true;
        }
        else
        {
            _panelDetalleNegativo.Visible = false;
        }

        _dgvDetalle.DataSource = detalle.Detalles.ToList();
    }

    private void LimpiarDetalle()
    {
        _lblDetEmpleado.Text = "Empleado: —";
        _lblDetLegajo.Text = "Legajo: —";
        _lblDetDni.Text = "DNI: —";
        _lblDetPeriodo.Text = "Período: —";
        _lblDetPuesto.Text = "Área / Rol: —";
        _lblDetFechaLiquidacion.Text = "Fecha liquidación: —";
        _lblDetSueldoNeto.Text = "Sueldo Neto: —";
        _lblDetSueldoNeto.ForeColor = UiTheme.Primary;
        _panelDetalleNegativo.Visible = false;
        _dgvDetalle.DataSource = Array.Empty<LiquidacionDetalleLineaDto>();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UseWaitCursor = busy;
        _chkTodosAnios.Enabled = !busy;
        _nudAnio.Enabled = !busy && !_chkTodosAnios.Checked;
        _cmbMes.Enabled = !busy;
        _cmbEmpleado.Enabled = !busy;
        _btnBuscar.Enabled = !busy;
        _btnLimpiar.Enabled = !busy;
        _dgvLiquidaciones.Enabled = !busy;
        _btnAnular.Enabled = !busy && _dgvLiquidaciones.SelectedRows.Count > 0;
    }

    private static string FormatearCategoria(CategoriaDetalleLiquidacion categoria)
        => categoria switch
        {
            CategoriaDetalleLiquidacion.SueldoBase => "Sueldo Base",
            CategoriaDetalleLiquidacion.Adicional => "Adicional",
            CategoriaDetalleLiquidacion.HorasExtras50 => "Horas Extras 50%",
            CategoriaDetalleLiquidacion.HorasExtras100 => "Horas Extras 100%",
            CategoriaDetalleLiquidacion.Deduccion => "Deducción",
            CategoriaDetalleLiquidacion.DescuentoDemora => "Descuento Demora",
            _ => categoria.ToString()
        };

    private static List<FiltroMesItem> CrearItemsMes()
    {
        var items = new List<FiltroMesItem> { new(null, "Todos los meses") };
        for (int i = 0; i < NombresMeses.Length; i++)
            items.Add(new FiltroMesItem(i + 1, $"{i + 1:D2} - {NombresMeses[i]}"));
        return items;
    }

    private static Label CrearEtiquetaInline(string texto)
        => new()
        {
            Text = texto,
            Font = UiTheme.FuenteNegrita,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 7, 6, 0)
        };

    private static Label CrearEtiquetaCabecera(string texto)
        => new()
        {
            Text = texto,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 8, 2)
        };
}
