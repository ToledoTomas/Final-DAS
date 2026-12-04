using System.Globalization;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Services;
using InfusionesLitoral.WinForms.Navigation;
using Microsoft.Extensions.DependencyInjection;

namespace InfusionesLitoral.WinForms.Views;

/// <summary>
/// Vista para importar empleados y asistencias desde archivos Excel (.xlsx) y consultar las asistencias cargadas.
/// </summary>
public sealed class ImportacionExcelView : UserControl
{
    private sealed record FiltroMesItem(int? Mes, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private sealed record FiltroEmpleadoItem(int? Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    private static readonly string[] NombresMeses =
    [
        "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
        "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"
    ];

    private readonly IServiceScopeFactory _scopeFactory;

    private TextBox _txtRutaArchivo = null!;
    private Button _btnSeleccionarArchivo = null!;
    private CheckBox _chkImportarEmpleados = null!;
    private CheckBox _chkImportarAsistencias = null!;
    private Button _btnImportar = null!;

    private Label _lblEmpleadosImportados = null!;
    private Label _lblEmpleadosOmitidos = null!;
    private Label _lblAsistenciasImportadas = null!;
    private Label _lblAsistenciasOmitidas = null!;
    private Label _lblResumenMensajes = null!;
    private ListBox _lstMensajes = null!;

    private CheckBox _chkTodosAnios = null!;
    private NumericUpDown _nudAnio = null!;
    private ComboBox _cmbMes = null!;
    private ComboBox _cmbEmpleado = null!;
    private Button _btnFiltrar = null!;
    private Button _btnLimpiarFiltros = null!;
    private DataGridView _dgvAsistencias = null!;
    private Label _lblCantidadAsistencias = null!;

    private bool _actualizandoUi;
    private bool _eventosFiltroSuscritos;
    private int _solicitudAsistenciasSeq;

    public ImportacionExcelView(IServiceScopeFactory scopeFactory)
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
            "Importación Excel y Asistencias",
            "Importe nómina de empleados y registros diarios de ingreso/salida desde archivos .xlsx y consulte el historial cargado.");

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            BackColor = UiTheme.NeutralBackground,
            SplitterWidth = 10,
            Size = new Size(1060, 560),
            Panel1MinSize = 230,
            Panel2MinSize = 190,
            SplitterDistance = 270
        };

        split.Panel1.Controls.Add(ConstruirPanelSuperior());
        split.Panel2.Controls.Add(ConstruirPanelAsistencias());

        Controls.Add(split);
        Controls.Add(header);

        Load += ImportacionExcelView_Load;
        ResumeLayout(performLayout: false);
    }

    private Control ConstruirPanelSuperior()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.NeutralBackground,
            Margin = new Padding(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        layout.Controls.Add(ConstruirTarjetaImportacion(), 0, 0);
        layout.Controls.Add(ConstruirTarjetaResultado(), 1, 0);
        return layout;
    }

    private Control ConstruirTarjetaImportacion()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;
        card.Margin = new Padding(0, 0, 6, 0);
        card.AutoScroll = true;

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = UiTheme.CardBackground
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var lblTitulo = UiTheme.CrearTituloSeccion("Archivo y Opciones");

        var filaArchivo = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.CardBackground,
            Margin = new Padding(0, 2, 0, 8)
        };
        filaArchivo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        filaArchivo.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _txtRutaArchivo = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            ReadOnly = true,
            BackColor = UiTheme.NeutralBackground,
            ForeColor = UiTheme.TextPrimary,
            PlaceholderText = "Ningún archivo seleccionado...",
            Margin = new Padding(0, 4, 8, 4)
        };

        _btnSeleccionarArchivo = UiTheme.CrearBotonSecundario("Seleccionar archivo Excel...", 195);
        _btnSeleccionarArchivo.Margin = new Padding(0);
        _btnSeleccionarArchivo.Click += BtnSeleccionarArchivo_Click;

        filaArchivo.Controls.Add(_txtRutaArchivo, 0, 0);
        filaArchivo.Controls.Add(_btnSeleccionarArchivo, 1, 0);

        _chkImportarEmpleados = new CheckBox
        {
            Text = "Importar Empleados (hoja \"Empleados\")",
            Checked = true,
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextPrimary,
            Margin = new Padding(0, 4, 0, 2)
        };

        _chkImportarAsistencias = new CheckBox
        {
            Text = "Importar Asistencias (hoja \"Ingreso\")",
            Checked = true,
            AutoSize = true,
            Font = UiTheme.FuenteNormal,
            ForeColor = UiTheme.TextPrimary,
            Margin = new Padding(0, 2, 0, 8)
        };

        var botones = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 4, 0, 0)
        };

        _btnImportar = UiTheme.CrearBotonPrimario("Importar", 140);
        _btnImportar.Click += BtnImportar_Click;
        botones.Controls.Add(_btnImportar);

        int row = 0;
        form.Controls.Add(lblTitulo, 0, row++);
        form.Controls.Add(UiTheme.CrearEtiquetaCampo("Archivo Excel (.xlsx)"), 0, row++);
        form.Controls.Add(filaArchivo, 0, row++);
        form.Controls.Add(_chkImportarEmpleados, 0, row++);
        form.Controls.Add(_chkImportarAsistencias, 0, row++);
        form.Controls.Add(botones, 0, row);

        card.Controls.Add(form);
        return card;
    }

    private Control ConstruirTarjetaResultado()
    {
        var card = UiTheme.CrearTarjeta();
        card.Dock = DockStyle.Fill;
        card.Margin = new Padding(6, 0, 0, 0);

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

        var lblTitulo = UiTheme.CrearTituloSeccion("Resumen de Importación");

        var contadores = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 2,
            BackColor = UiTheme.NeutralBackground,
            Padding = new Padding(10, 8, 10, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        contadores.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        contadores.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        contadores.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        contadores.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        _lblEmpleadosImportados = CrearValorContador("0", UiTheme.Primary);
        _lblEmpleadosOmitidos = CrearValorContador("0", UiTheme.TextMuted);
        _lblAsistenciasImportadas = CrearValorContador("0", UiTheme.Primary);
        _lblAsistenciasOmitidas = CrearValorContador("0", UiTheme.TextMuted);

        contadores.Controls.Add(CrearEtiquetaContador("Empleados importados"), 0, 0);
        contadores.Controls.Add(CrearEtiquetaContador("Empleados omitidos"), 1, 0);
        contadores.Controls.Add(CrearEtiquetaContador("Asistencias importadas"), 2, 0);
        contadores.Controls.Add(CrearEtiquetaContador("Asistencias omitidas"), 3, 0);

        contadores.Controls.Add(_lblEmpleadosImportados, 0, 1);
        contadores.Controls.Add(_lblEmpleadosOmitidos, 1, 1);
        contadores.Controls.Add(_lblAsistenciasImportadas, 2, 1);
        contadores.Controls.Add(_lblAsistenciasOmitidas, 3, 1);

        _lblResumenMensajes = UiTheme.CrearEtiquetaCampo("Advertencias y errores por fila");
        _lblResumenMensajes.Margin = new Padding(0, 0, 0, 4);

        _lstMensajes = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.FuenteNormal,
            BorderStyle = BorderStyle.FixedSingle,
            HorizontalScrollbar = true,
            IntegralHeight = false
        };
        _lstMensajes.Items.Add("Seleccione un archivo .xlsx y presione Importar.");
        ActualizarHorizontalExtentMensajes();

        layout.Controls.Add(lblTitulo, 0, 0);
        layout.Controls.Add(contadores, 0, 1);
        layout.Controls.Add(_lblResumenMensajes, 0, 2);
        layout.Controls.Add(_lstMensajes, 0, 3);

        card.Controls.Add(layout);
        return card;
    }

    private Control ConstruirPanelAsistencias()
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
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblTitulo = UiTheme.CrearTituloSeccion("Asistencias Cargadas");
        lblTitulo.Margin = new Padding(0, 0, 0, 6);

        var filtrosBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = UiTheme.CardBackground,
            Margin = new Padding(0, 0, 0, 8)
        };

        var lblAnio = CrearEtiquetaInline("Año:");
        _chkTodosAnios = new CheckBox
        {
            Text = "Todos",
            Checked = true,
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
            Enabled = false,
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
            Width = 250,
            Margin = new Padding(0, 4, 14, 0),
            DisplayMember = nameof(FiltroEmpleadoItem.Nombre)
        };

        _btnFiltrar = UiTheme.CrearBotonPrimario("Buscar", 90);
        _btnFiltrar.Margin = new Padding(0, 0, 8, 0);
        _btnFiltrar.Click += Filtro_Changed;

        _btnLimpiarFiltros = UiTheme.CrearBotonSecundario("Limpiar", 88);
        _btnLimpiarFiltros.Margin = new Padding(0);
        _btnLimpiarFiltros.Click += BtnLimpiarFiltros_Click;

        filtrosBar.Controls.AddRange(
        [
            lblAnio, _chkTodosAnios, _nudAnio,
            lblMes, _cmbMes,
            lblEmpleado, _cmbEmpleado,
            _btnFiltrar, _btnLimpiarFiltros
        ]);

        _dgvAsistencias = new DataGridView { Dock = DockStyle.Fill };
        UiTheme.ConfigurarGrilla(_dgvAsistencias);

        var colLegajo = UiTheme.CrearColumnaTexto(nameof(AsistenciaListadoDto.Legajo), "Legajo", 12F);
        colLegajo.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        var colEmpleado = UiTheme.CrearColumnaTexto(nameof(AsistenciaListadoDto.EmpleadoNombreCompleto), "Empleado", 38F);

        var colFecha = UiTheme.CrearColumnaTexto(nameof(AsistenciaListadoDto.Fecha), "Fecha", 18F);
        colFecha.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        var colEntrada = UiTheme.CrearColumnaTexto(nameof(AsistenciaListadoDto.HoraEntrada), "Hora de entrada", 16F);
        colEntrada.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        var colSalida = UiTheme.CrearColumnaTexto(nameof(AsistenciaListadoDto.HoraSalida), "Hora de salida", 16F);
        colSalida.DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter };

        _dgvAsistencias.Columns.AddRange([colLegajo, colEmpleado, colFecha, colEntrada, colSalida]);
        _dgvAsistencias.CellFormatting += DgvAsistencias_CellFormatting;

        _lblCantidadAsistencias = new Label
        {
            Text = "Mostrando 0 asistencias",
            Font = UiTheme.FuentePequena,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0)
        };

        layout.Controls.Add(lblTitulo, 0, 0);
        layout.Controls.Add(filtrosBar, 0, 1);
        layout.Controls.Add(_dgvAsistencias, 0, 2);
        layout.Controls.Add(_lblCantidadAsistencias, 0, 3);

        card.Controls.Add(layout);
        return card;
    }

    private async void ImportacionExcelView_Load(object? sender, EventArgs e)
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

            await CargarAsistenciasAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"No se pudieron cargar las asistencias iniciales.\n\n{ex.Message}");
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

    private void BtnSeleccionarArchivo_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Seleccionar archivo Excel",
            Filter = "Archivos Excel (*.xlsx)|*.xlsx|Todos los archivos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
            RestoreDirectory = true
        };

        if (!string.IsNullOrWhiteSpace(_txtRutaArchivo.Text))
        {
            var directorio = Path.GetDirectoryName(_txtRutaArchivo.Text);
            if (!string.IsNullOrWhiteSpace(directorio) && Directory.Exists(directorio))
                dialog.InitialDirectory = directorio;
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
            _txtRutaArchivo.Text = dialog.FileName;
    }

    private async void BtnImportar_Click(object? sender, EventArgs e)
    {
        try
        {
            var rutaArchivo = _txtRutaArchivo.Text.Trim();
            if (string.IsNullOrWhiteSpace(rutaArchivo))
            {
                UiTheme.MostrarAdvertencia(this, "Seleccione un archivo Excel (.xlsx) antes de importar.");
                _btnSeleccionarArchivo.Focus();
                return;
            }

            var importarEmpleados = _chkImportarEmpleados.Checked;
            var importarAsistencias = _chkImportarAsistencias.Checked;
            if (!importarEmpleados && !importarAsistencias)
            {
                UiTheme.MostrarAdvertencia(this, "Debe marcar al menos una opción: Importar Empleados o Importar Asistencias (Ingreso).");
                return;
            }

            SetBusy(true);
            ResultadoImportacionDto? resumen;
            string? errorImportacion = null;

            using (var scope = _scopeFactory.CreateScope())
            {
                var servicio = scope.ServiceProvider.GetRequiredService<IImportacionExcelService>();
                var res = await servicio.ImportarAsync(rutaArchivo, importarEmpleados, importarAsistencias);

                if (IsDisposed)
                    return;

                if (res.IsFailure || res.Value is null)
                {
                    errorImportacion = res.Error;
                    resumen = null;
                }
                else
                {
                    resumen = res.Value;
                }
            }

            if (errorImportacion is not null)
            {
                MostrarErrorImportacion(errorImportacion);
                UiTheme.MostrarError(this, errorImportacion);
                return;
            }

            MostrarResultadoImportacion(resumen!);

            await CargarEmpleadosFiltroAsync();
            if (IsDisposed)
                return;

            await CargarAsistenciasAsync();
            if (IsDisposed)
                return;

            var totalAvisos = resumen!.Errores.Count + resumen.Advertencias.Count;
            var mensajeResumen =
                $"Empleados: {resumen.EmpleadosImportados} importados, {resumen.EmpleadosOmitidos} omitidos.\n" +
                $"Asistencias: {resumen.AsistenciasImportadas} importadas, {resumen.AsistenciasOmitidas} omitidas.";

            var sinNovedades = resumen.EmpleadosImportados == 0 && resumen.AsistenciasImportadas == 0 &&
                               resumen.EmpleadosOmitidos + resumen.AsistenciasOmitidas > 0;

            if (totalAvisos == 0 && sinNovedades)
            {
                UiTheme.MostrarAdvertencia(
                    this,
                    "No se importaron registros nuevos: todos los empleados y asistencias del archivo ya estaban cargados " +
                    $"en el sistema (se omitieron para evitar duplicados).\n\n{mensajeResumen}");
            }
            else if (totalAvisos > 0)
            {
                UiTheme.MostrarAdvertencia(
                    this,
                    $"Importación finalizada con {totalAvisos} advertencia(s)/error(es) por fila.\n\n{mensajeResumen}\n\nRevise el detalle en el listado de mensajes.");
            }
            else
            {
                UiTheme.MostrarExito(this, $"Importación completada correctamente.\n\n{mensajeResumen}");
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error inesperado durante la importación.\n\n{ex.Message}");
        }
        finally
        {
            if (!IsDisposed)
                SetBusy(false);
        }
    }

    private async void ChkTodosAnios_CheckedChanged(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        _nudAnio.Enabled = !_chkTodosAnios.Checked;

        try
        {
            await CargarAsistenciasAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al filtrar asistencias.\n\n{ex.Message}");
        }
    }

    private async void Filtro_Changed(object? sender, EventArgs e)
    {
        if (_actualizandoUi)
            return;

        try
        {
            await CargarAsistenciasAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al consultar asistencias.\n\n{ex.Message}");
        }
    }

    private async void BtnLimpiarFiltros_Click(object? sender, EventArgs e)
    {
        try
        {
            _actualizandoUi = true;
            try
            {
                _chkTodosAnios.Checked = true;
                _nudAnio.Value = 2026;
                _nudAnio.Enabled = false;
                _cmbMes.SelectedIndex = 0;
                if (_cmbEmpleado.Items.Count > 0)
                    _cmbEmpleado.SelectedIndex = 0;
            }
            finally
            {
                _actualizandoUi = false;
            }

            await CargarAsistenciasAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                UiTheme.MostrarError(this, $"Error al limpiar los filtros de asistencias.\n\n{ex.Message}");
        }
    }

    private void DgvAsistencias_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _dgvAsistencias.Rows.Count || e.ColumnIndex < 0)
            return;

        var prop = _dgvAsistencias.Columns[e.ColumnIndex].DataPropertyName;
        if (prop == nameof(AsistenciaListadoDto.Fecha) && e.Value is DateOnly fecha)
        {
            e.Value = fecha.ToString("dd/MM/yyyy", UiTheme.CulturaArgentina);
            e.FormattingApplied = true;
        }
        else if ((prop == nameof(AsistenciaListadoDto.HoraEntrada) || prop == nameof(AsistenciaListadoDto.HoraSalida)) &&
                 e.Value is TimeOnly hora)
        {
            e.Value = hora.ToString("HH:mm", CultureInfo.InvariantCulture);
            e.FormattingApplied = true;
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

    private async Task CargarAsistenciasAsync()
    {
        int? anio = _chkTodosAnios.Checked ? null : (int)_nudAnio.Value;
        int? mes = _cmbMes.SelectedItem is FiltroMesItem mesItem ? mesItem.Mes : null;
        int? empleadoId = _cmbEmpleado.SelectedItem is FiltroEmpleadoItem empItem ? empItem.Id : null;

        var seq = ++_solicitudAsistenciasSeq;
        List<AsistenciaListadoDto> asistencias;
        using (var scope = _scopeFactory.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<IImportacionExcelService>();
            asistencias = (await servicio.ListarAsistenciasAsync(anio, mes, empleadoId)).ToList();
        }

        if (IsDisposed || seq != _solicitudAsistenciasSeq)
            return;

        _actualizandoUi = true;
        try
        {
            _dgvAsistencias.DataSource = asistencias;
            _lblCantidadAsistencias.Text = asistencias.Count == 1
                ? "Mostrando 1 asistencia"
                : $"Mostrando {asistencias.Count} asistencias";
        }
        finally
        {
            _actualizandoUi = false;
        }
    }

    private void MostrarResultadoImportacion(ResultadoImportacionDto resultado)
    {
        _lblEmpleadosImportados.Text = resultado.EmpleadosImportados.ToString(UiTheme.CulturaArgentina);
        _lblEmpleadosOmitidos.Text = resultado.EmpleadosOmitidos.ToString(UiTheme.CulturaArgentina);
        _lblAsistenciasImportadas.Text = resultado.AsistenciasImportadas.ToString(UiTheme.CulturaArgentina);
        _lblAsistenciasOmitidas.Text = resultado.AsistenciasOmitidas.ToString(UiTheme.CulturaArgentina);

        _lstMensajes.BeginUpdate();
        try
        {
            _lstMensajes.Items.Clear();
            _lstMensajes.HorizontalExtent = 0;

            foreach (var adv in resultado.Advertencias)
                _lstMensajes.Items.Add($"[Advertencia] {adv}");

            foreach (var err in resultado.Errores)
                _lstMensajes.Items.Add(err);

            if (_lstMensajes.Items.Count == 0)
            {
                _lblResumenMensajes.Text = "Advertencias y errores por fila (0)";
                _lstMensajes.Items.Add("Importación procesada sin errores ni advertencias.");
            }
            else
            {
                var total = resultado.Advertencias.Count + resultado.Errores.Count;
                _lblResumenMensajes.Text = $"Advertencias y errores por fila ({total})";
            }

            ActualizarHorizontalExtentMensajes();
        }
        finally
        {
            _lstMensajes.EndUpdate();
        }
    }

    private void MostrarErrorImportacion(string mensajeError)
    {
        _lblEmpleadosImportados.Text = "0";
        _lblEmpleadosOmitidos.Text = "0";
        _lblAsistenciasImportadas.Text = "0";
        _lblAsistenciasOmitidas.Text = "0";
        _lblResumenMensajes.Text = "Errores de lectura / importación";

        _lstMensajes.BeginUpdate();
        try
        {
            _lstMensajes.Items.Clear();
            _lstMensajes.HorizontalExtent = 0;
            foreach (var linea in mensajeError.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
                _lstMensajes.Items.Add(linea);

            ActualizarHorizontalExtentMensajes();
        }
        finally
        {
            _lstMensajes.EndUpdate();
        }
    }

    private void ActualizarHorizontalExtentMensajes()
    {
        int maxWidth = 0;
        foreach (var item in _lstMensajes.Items)
        {
            var texto = item?.ToString();
            if (string.IsNullOrEmpty(texto))
                continue;

            var width = TextRenderer.MeasureText(texto, _lstMensajes.Font).Width;
            if (width > maxWidth)
                maxWidth = width;
        }

        _lstMensajes.HorizontalExtent = maxWidth > 0 ? maxWidth + 16 : 0;
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _btnSeleccionarArchivo.Enabled = !busy;
        _chkImportarEmpleados.Enabled = !busy;
        _chkImportarAsistencias.Enabled = !busy;
        _btnImportar.Enabled = !busy;
        _chkTodosAnios.Enabled = !busy;
        _nudAnio.Enabled = !busy && !_chkTodosAnios.Checked;
        _cmbMes.Enabled = !busy;
        _cmbEmpleado.Enabled = !busy;
        _btnFiltrar.Enabled = !busy;
        _btnLimpiarFiltros.Enabled = !busy;
    }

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

    private static Label CrearEtiquetaContador(string texto)
        => new()
        {
            Text = texto,
            Font = UiTheme.FuentePequena,
            ForeColor = UiTheme.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 2)
        };

    private static Label CrearValorContador(string valor, Color color)
        => new()
        {
            Text = valor,
            Font = UiTheme.FuenteTitulo,
            ForeColor = color,
            AutoSize = true,
            Margin = new Padding(0)
        };
}
