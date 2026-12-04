using System.Globalization;

namespace InfusionesLitoral.WinForms.Navigation;

/// <summary>
/// Paleta visual, tipografía y utilidades compartidas de estilo para la aplicación WinForms.
/// </summary>
public static class UiTheme
{
    public static readonly CultureInfo CulturaArgentina = CultureInfo.GetCultureInfo("es-AR");

    public static readonly Color SidebarBackground = ColorTranslator.FromHtml("#1B4332");
    public static readonly Color SidebarActive = ColorTranslator.FromHtml("#2D6A4F");
    public static readonly Color SidebarHover = ColorTranslator.FromHtml("#24553F");
    public static readonly Color SidebarText = Color.White;
    public static readonly Color SidebarMutedText = ColorTranslator.FromHtml("#B7E4C7");

    public static readonly Color Primary = ColorTranslator.FromHtml("#2D6A4F");
    public static readonly Color PrimaryHover = ColorTranslator.FromHtml("#1B4332");
    public static readonly Color Secondary = ColorTranslator.FromHtml("#52606D");
    public static readonly Color SecondaryHover = ColorTranslator.FromHtml("#3E4C59");
    public static readonly Color Danger = ColorTranslator.FromHtml("#B02A37");
    public static readonly Color DangerHover = ColorTranslator.FromHtml("#8C1D28");
    public static readonly Color Warning = ColorTranslator.FromHtml("#B86E00");
    public static readonly Color WarningHover = ColorTranslator.FromHtml("#945800");

    public static readonly Color NeutralBackground = ColorTranslator.FromHtml("#F4F6F8");
    public static readonly Color CardBackground = Color.White;
    public static readonly Color BorderColor = ColorTranslator.FromHtml("#DCE1E6");
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#1F2933");
    public static readonly Color TextMuted = ColorTranslator.FromHtml("#52606D");
    public static readonly Color GridAlternatingRow = ColorTranslator.FromHtml("#F8FAFB");
    public static readonly Color GridSelectionBack = ColorTranslator.FromHtml("#D8F3DC");
    public static readonly Color GridSelectionFore = ColorTranslator.FromHtml("#1B4332");
    public static readonly Color InactiveRowFore = ColorTranslator.FromHtml("#6C757D");

    public static readonly Font FuenteTitulo = new("Segoe UI", 15F, FontStyle.Bold);
    public static readonly Font FuenteSubtitulo = new("Segoe UI", 11F, FontStyle.Bold);
    public static readonly Font FuenteSeccion = new("Segoe UI", 10F, FontStyle.Bold);
    public static readonly Font FuenteNormal = new("Segoe UI", 9.5F, FontStyle.Regular);
    public static readonly Font FuenteNegrita = new("Segoe UI", 9.5F, FontStyle.Bold);
    public static readonly Font FuentePequena = new("Segoe UI", 8.5F, FontStyle.Regular);
    public static Font FuenteSidebarMarca { get; } = new("Segoe UI", 11.5F, FontStyle.Bold);
    public static Font FuenteSidebarSeccion { get; } = new("Segoe UI", 8.5F, FontStyle.Bold);

    public static string FormatearMoneda(decimal monto)
        => monto.ToString("$ #,##0.00", CulturaArgentina);

    public static Panel CrearHeaderVista(string titulo, string subtitulo)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = NeutralBackground,
            Padding = new Padding(0, 0, 0, 12),
            Margin = new Padding(0)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblTitulo = new Label
        {
            Text = titulo,
            Font = FuenteTitulo,
            ForeColor = TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 2)
        };

        var lblSubtitulo = new Label
        {
            Text = subtitulo,
            Font = FuenteNormal,
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(2, 0, 0, 0)
        };

        panel.Controls.Add(lblTitulo, 0, 0);
        panel.Controls.Add(lblSubtitulo, 0, 1);
        return panel;
    }

    public static Panel CrearTarjeta(Padding? padding = null)
    {
        var panel = new Panel
        {
            BackColor = CardBackground,
            Padding = padding ?? new Padding(14),
            Margin = new Padding(0)
        };

        panel.Paint += (_, e) =>
        {
            if (panel.Width <= 1 || panel.Height <= 1)
                return;

            using var pen = new Pen(BorderColor, 1F);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };

        return panel;
    }

    public static Label CrearEtiquetaCampo(string texto)
        => new()
        {
            Text = texto,
            Font = FuenteNegrita,
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 3)
        };

    public static Label CrearTituloSeccion(string texto)
        => new()
        {
            Text = texto,
            Font = FuenteSubtitulo,
            ForeColor = TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        };

    public static Button CrearBotonPrimario(string texto, int anchoMinimo = 110)
        => CrearBoton(texto, Primary, PrimaryHover, Color.White, anchoMinimo);

    public static Button CrearBotonSecundario(string texto, int anchoMinimo = 100)
        => CrearBoton(texto, Secondary, SecondaryHover, Color.White, anchoMinimo);

    public static Button CrearBotonPeligro(string texto, int anchoMinimo = 110)
        => CrearBoton(texto, Danger, DangerHover, Color.White, anchoMinimo);

    public static Button CrearBotonAdvertencia(string texto, int anchoMinimo = 110)
        => CrearBoton(texto, Warning, WarningHover, Color.White, anchoMinimo);

    public static void AplicarEstiloEstadoBoton(Button boton, bool estaActivo)
    {
        if (estaActivo)
        {
            boton.Text = "Desactivar";
            boton.BackColor = Warning;
            boton.FlatAppearance.MouseOverBackColor = WarningHover;
        }
        else
        {
            boton.Text = "Activar";
            boton.BackColor = Primary;
            boton.FlatAppearance.MouseOverBackColor = PrimaryHover;
        }
    }

    private static Button CrearBoton(string texto, Color backColor, Color hoverColor, Color foreColor, int anchoMinimo)
    {
        var btn = new Button
        {
            Text = texto,
            BackColor = backColor,
            ForeColor = foreColor,
            Font = FuenteNegrita,
            FlatStyle = FlatStyle.Flat,
            Height = 34,
            MinimumSize = new Size(anchoMinimo, 34),
            AutoSize = true,
            Padding = new Padding(12, 0, 12, 0),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = hoverColor;
        return btn;
    }

    public static void ConfigurarGrilla(DataGridView grid)
    {
        grid.ReadOnly = true;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.AutoGenerateColumns = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = CardBackground;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = BorderColor;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 36;
        grid.RowTemplate.Height = 30;

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = NeutralBackground,
            ForeColor = TextPrimary,
            Font = FuenteNegrita,
            SelectionBackColor = NeutralBackground,
            SelectionForeColor = TextPrimary,
            Padding = new Padding(6, 0, 6, 0)
        };

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = CardBackground,
            ForeColor = TextPrimary,
            Font = FuenteNormal,
            SelectionBackColor = GridSelectionBack,
            SelectionForeColor = GridSelectionFore,
            Padding = new Padding(6, 0, 6, 0)
        };

        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = GridAlternatingRow
        };
    }

    public static DataGridViewTextBoxColumn CrearColumnaTexto(string dataPropertyName, string headerText, float fillWeight = 100f)
        => new()
        {
            DataPropertyName = dataPropertyName,
            HeaderText = headerText,
            FillWeight = fillWeight,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };

    public static DataGridViewTextBoxColumn CrearColumnaMoneda(string dataPropertyName, string headerText, float fillWeight = 100f)
        => new()
        {
            DataPropertyName = dataPropertyName,
            HeaderText = headerText,
            FillWeight = fillWeight,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = "$ #,##0.00",
                FormatProvider = CulturaArgentina,
                Alignment = DataGridViewContentAlignment.MiddleRight
            }
        };

    public static void FormatearEstadoEnGrilla(DataGridView grid, DataGridViewCellFormattingEventArgs e, string nombreColumnaEstado, Func<object, bool> esActivo)
    {
        if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count || e.ColumnIndex < 0 || e.ColumnIndex >= grid.Columns.Count)
            return;

        var row = grid.Rows[e.RowIndex];
        if (row.DataBoundItem is not null && !esActivo(row.DataBoundItem) && e.CellStyle is not null)
            e.CellStyle.ForeColor = InactiveRowFore;

        if (grid.Columns[e.ColumnIndex].DataPropertyName == nombreColumnaEstado && e.Value is bool activo)
        {
            e.Value = activo ? "Activo" : "Inactivo";
            e.FormattingApplied = true;
        }
    }

    public static bool SeleccionarFila<T>(DataGridView grid, Func<T, bool>? predicado = null) where T : class
    {
        grid.ClearSelection();
        if (grid.Rows.Count == 0)
            return false;

        DataGridViewRow? filaObjetivo = null;
        var coincidencias = false;

        if (predicado is not null)
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.DataBoundItem is T item && predicado(item))
                {
                    filaObjetivo = row;
                    coincidencias = true;
                    break;
                }
            }
        }

        filaObjetivo ??= grid.Rows[0];
        var celdaVisible = filaObjetivo.Cells.Cast<DataGridViewCell>().FirstOrDefault(c => c.Visible);
        if (celdaVisible is not null)
            grid.CurrentCell = celdaVisible;
        filaObjetivo.Selected = true;

        return coincidencias;
    }

    public static void MostrarError(IWin32Window? owner, string mensaje, string titulo = "Error")
        => MessageBox.Show(owner, mensaje, titulo, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void MostrarAdvertencia(IWin32Window? owner, string mensaje, string titulo = "Atención")
        => MessageBox.Show(owner, mensaje, titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void MostrarExito(IWin32Window? owner, string mensaje, string titulo = "Operación exitosa")
        => MessageBox.Show(owner, mensaje, titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirmar(IWin32Window? owner, string mensaje, string titulo = "Confirmar acción")
        => MessageBox.Show(owner, mensaje, titulo, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
