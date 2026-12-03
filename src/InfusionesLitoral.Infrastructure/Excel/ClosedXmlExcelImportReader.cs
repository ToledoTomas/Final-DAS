using System.Globalization;
using ClosedXML.Excel;
using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;

namespace InfusionesLitoral.Infrastructure.Excel;

/// <summary>
/// Lector de archivos Excel (.xlsx) basado en ClosedXML para importar empleados y asistencias.
/// </summary>
public class ClosedXmlExcelImportReader : IExcelImportReader
{
    private const string HojaEmpleadosNombre = "Empleados";
    private const string HojaEmpleadosNormalizada = "EMPLEADOS";
    private const string HojaIngresoNombre = "Ingreso";
    private const string HojaIngresoNormalizada = "INGRESO";

    private static readonly CultureInfo EsArCulture = CultureInfo.GetCultureInfo("es-AR");

    private static readonly string[] DateFormats =
    [
        "dd/MM/yyyy",
        "d/M/yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
        "yyyy-MM-dd",
        "yyyy/MM/dd",
        "MM/dd/yyyy",
        "M/d/yyyy",
        "dd/MM/yyyy HH:mm:ss",
        "d/M/yyyy H:mm:ss",
        "yyyy-MM-ddTHH:mm:ss"
    ];

    private static readonly string[] TimeFormats =
    [
        "HH:mm",
        "H:mm",
        "HH:mm:ss",
        "H:mm:ss"
    ];

    private static readonly (string Clave, string Etiqueta)[] ColumnasEmpleados =
    [
        ("LEGAJO", "Legajo"),
        ("DNI", "DNI"),
        ("NOMBRE", "Nombre"),
        ("APELLIDO", "Apellido"),
        ("FECHA DE INGRESO", "Fecha de ingreso"),
        ("AREA", "Área"),
        ("ROL", "Rol")
    ];

    private static readonly (string Clave, string Etiqueta)[] ColumnasIngreso =
    [
        ("FECHA", "Fecha"),
        ("LEGAJO", "Legajo"),
        ("HORA DE ENTRADA", "Hora de entrada"),
        ("HORA DE SALIDA", "Hora de salida")
    ];

    public ExcelImportData LeerArchivo(string rutaArchivo, bool leerEmpleados, bool leerAsistencias)
    {
        if (!leerEmpleados && !leerAsistencias)
            return new ExcelImportData([], [], []);

        if (string.IsNullOrWhiteSpace(rutaArchivo))
            return new ExcelImportData([], [], ["Debe especificar la ruta del archivo Excel."]);

        var ruta = rutaArchivo.Trim();
        if (!File.Exists(ruta))
            return new ExcelImportData([], [], [$"No se encontró el archivo Excel en la ruta '{ruta}'."]);

        XLWorkbook workbook;
        try
        {
            using var stream = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            workbook = new XLWorkbook(stream);
        }
        catch (Exception ex)
        {
            return new ExcelImportData([], [], [$"No se pudo abrir el archivo Excel '{Path.GetFileName(ruta)}': {ex.Message}"]);
        }

        using (workbook)
        {
            var empleados = new List<ExcelEmpleadoRow>();
            var asistencias = new List<ExcelAsistenciaRow>();
            var errores = new List<string>();

            if (leerEmpleados)
                LeerHojaEmpleados(workbook, empleados, errores);

            if (leerAsistencias)
                LeerHojaIngreso(workbook, asistencias, errores);

            return new ExcelImportData(empleados, asistencias, errores);
        }
    }

    private static void LeerHojaEmpleados(
        XLWorkbook workbook,
        List<ExcelEmpleadoRow> empleados,
        List<string> errores)
    {
        if (!TryObtenerHojaYColumnas(
                workbook,
                HojaEmpleadosNombre,
                HojaEmpleadosNormalizada,
                ColumnasEmpleados,
                errores,
                out var hoja,
                out var columnas))
        {
            return;
        }

        foreach (var fila in hoja!.RowsUsed().Where(r => r.RowNumber() > 1))
        {
            int numeroFila = fila.RowNumber();
            try
            {
                if (EsFilaVacia(fila))
                    continue;

                if (!TryReadInt(fila.Cell(columnas!["LEGAJO"]), out int legajo))
                {
                    errores.Add($"Hoja {HojaEmpleadosNombre}, fila {numeroFila}: el legajo '{ObtenerTextoSeguro(fila.Cell(columnas["LEGAJO"]))}' no es un entero válido.");
                    continue;
                }

                string dni = ReadText(fila.Cell(columnas["DNI"]));
                string nombre = ReadText(fila.Cell(columnas["NOMBRE"]));
                string apellido = ReadText(fila.Cell(columnas["APELLIDO"]));
                string area = ReadText(fila.Cell(columnas["AREA"]));
                string rol = ReadText(fila.Cell(columnas["ROL"]));

                if (string.IsNullOrWhiteSpace(dni) ||
                    string.IsNullOrWhiteSpace(nombre) ||
                    string.IsNullOrWhiteSpace(apellido) ||
                    string.IsNullOrWhiteSpace(area) ||
                    string.IsNullOrWhiteSpace(rol))
                {
                    errores.Add($"Hoja {HojaEmpleadosNombre}, fila {numeroFila}: faltan datos obligatorios (DNI, Nombre, Apellido, Área o Rol).");
                    continue;
                }

                if (!TryReadDate(fila.Cell(columnas["FECHA DE INGRESO"]), out var fechaIngreso))
                {
                    errores.Add($"Hoja {HojaEmpleadosNombre}, fila {numeroFila}: la fecha de ingreso '{ObtenerTextoSeguro(fila.Cell(columnas["FECHA DE INGRESO"]))}' no tiene un formato válido.");
                    continue;
                }

                empleados.Add(new ExcelEmpleadoRow(
                    numeroFila,
                    legajo,
                    dni,
                    nombre,
                    apellido,
                    fechaIngreso,
                    area,
                    rol));
            }
            catch (Exception ex)
            {
                errores.Add($"Hoja {HojaEmpleadosNombre}, fila {numeroFila}: error al leer la fila ({ex.Message}).");
            }
        }
    }

    private static void LeerHojaIngreso(
        XLWorkbook workbook,
        List<ExcelAsistenciaRow> asistencias,
        List<string> errores)
    {
        if (!TryObtenerHojaYColumnas(
                workbook,
                HojaIngresoNombre,
                HojaIngresoNormalizada,
                ColumnasIngreso,
                errores,
                out var hoja,
                out var columnas))
        {
            return;
        }

        foreach (var fila in hoja!.RowsUsed().Where(r => r.RowNumber() > 1))
        {
            int numeroFila = fila.RowNumber();
            try
            {
                if (EsFilaVacia(fila))
                    continue;

                if (!TryReadDate(fila.Cell(columnas!["FECHA"]), out var fecha))
                {
                    errores.Add($"Hoja {HojaIngresoNombre}, fila {numeroFila}: la fecha '{ObtenerTextoSeguro(fila.Cell(columnas["FECHA"]))}' no tiene un formato válido.");
                    continue;
                }

                if (!TryReadInt(fila.Cell(columnas["LEGAJO"]), out int legajo))
                {
                    errores.Add($"Hoja {HojaIngresoNombre}, fila {numeroFila}: el legajo '{ObtenerTextoSeguro(fila.Cell(columnas["LEGAJO"]))}' no es un entero válido.");
                    continue;
                }

                if (!TryReadTime(fila.Cell(columnas["HORA DE ENTRADA"]), out var horaEntrada))
                {
                    errores.Add($"Hoja {HojaIngresoNombre}, fila {numeroFila}: la hora de entrada '{ObtenerTextoSeguro(fila.Cell(columnas["HORA DE ENTRADA"]))}' no tiene un formato válido.");
                    continue;
                }

                if (!TryReadTime(fila.Cell(columnas["HORA DE SALIDA"]), out var horaSalida))
                {
                    errores.Add($"Hoja {HojaIngresoNombre}, fila {numeroFila}: la hora de salida '{ObtenerTextoSeguro(fila.Cell(columnas["HORA DE SALIDA"]))}' no tiene un formato válido.");
                    continue;
                }

                asistencias.Add(new ExcelAsistenciaRow(
                    numeroFila,
                    legajo,
                    fecha,
                    horaEntrada,
                    horaSalida));
            }
            catch (Exception ex)
            {
                errores.Add($"Hoja {HojaIngresoNombre}, fila {numeroFila}: error al leer la fila ({ex.Message}).");
            }
        }
    }

    private static bool TryObtenerHojaYColumnas(
        XLWorkbook workbook,
        string nombreHoja,
        string nombreNormalizado,
        IReadOnlyList<(string Clave, string Etiqueta)> requeridas,
        List<string> errores,
        out IXLWorksheet? hoja,
        out Dictionary<string, int>? columnas)
    {
        hoja = workbook.Worksheets.FirstOrDefault(ws => TextNormalizer.Normalize(ws.Name) == nombreNormalizado);
        if (hoja is null)
        {
            errores.Add($"No se encontró la hoja requerida '{nombreHoja}'.");
            columnas = null;
            return false;
        }

        columnas = MapearColumnas(hoja, nombreHoja, requeridas, errores);
        return columnas is not null;
    }

    private static Dictionary<string, int>? MapearColumnas(
        IXLWorksheet hoja,
        string nombreHoja,
        IReadOnlyList<(string Clave, string Etiqueta)> requeridas,
        List<string> errores)
    {
        var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
        var headerRow = hoja.Row(1);

        foreach (var cell in headerRow.CellsUsed())
        {
            var clave = TextNormalizer.Normalize(ObtenerTextoSeguro(cell));
            if (!string.IsNullOrEmpty(clave))
                mapa.TryAdd(clave, cell.Address.ColumnNumber);
        }

        bool faltaAlguna = false;
        foreach (var (clave, etiqueta) in requeridas)
        {
            if (!mapa.ContainsKey(clave))
            {
                errores.Add($"Hoja {nombreHoja}: falta la columna requerida '{etiqueta}'.");
                faltaAlguna = true;
            }
        }

        return faltaAlguna ? null : mapa;
    }

    private static bool EsFilaVacia(IXLRow fila)
        => fila.CellsUsed().All(c => string.IsNullOrWhiteSpace(ObtenerTextoSeguro(c)));

    private static string ObtenerTextoSeguro(IXLCell cell)
    {
        try
        {
            return cell.GetFormattedString().Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ObtenerTextoCelda(IXLCell cell, XLCellValue val)
    {
        if (val.IsBlank)
            return string.Empty;

        return val.Type == XLDataType.Text
            ? val.GetText().Trim()
            : cell.GetFormattedString().Trim();
    }

    private static string ReadText(IXLCell cell)
    {
        var val = cell.Value;
        if (val.IsBlank)
            return string.Empty;

        if (val.Type == XLDataType.Number)
        {
            double numero = val.GetNumber();
            if (double.IsFinite(numero) &&
                Math.Abs(numero - Math.Truncate(numero)) < 1e-9 &&
                numero is >= long.MinValue and <= long.MaxValue)
            {
                return ((long)Math.Truncate(numero)).ToString(CultureInfo.InvariantCulture);
            }

            return numero.ToString(CultureInfo.InvariantCulture);
        }

        return ObtenerTextoCelda(cell, val);
    }

    private static bool TryReadInt(IXLCell cell, out int value)
    {
        var val = cell.Value;
        if (val.Type == XLDataType.Number)
        {
            double numero = val.GetNumber();
            if (double.IsFinite(numero) &&
                Math.Abs(numero - Math.Truncate(numero)) < 1e-9 &&
                numero is >= int.MinValue and <= int.MaxValue)
            {
                value = (int)Math.Truncate(numero);
                return true;
            }

            value = 0;
            return false;
        }

        var texto = ObtenerTextoCelda(cell, val);
        return int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryReadDate(IXLCell cell, out DateOnly date)
    {
        var val = cell.Value;

        if (val.Type == XLDataType.DateTime)
        {
            date = DateOnly.FromDateTime(val.GetDateTime());
            return true;
        }

        if (val.Type == XLDataType.Number)
        {
            double serial = val.GetNumber();
            if (double.IsFinite(serial) && serial >= 1d && serial <= 2_958_465d)
            {
                date = DateOnly.FromDateTime(DateTime.FromOADate(serial));
                return true;
            }

            date = default;
            return false;
        }

        var texto = ObtenerTextoCelda(cell, val);
        if (string.IsNullOrWhiteSpace(texto))
        {
            date = default;
            return false;
        }

        if (DateOnly.TryParseExact(texto, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;

        if (DateTime.TryParseExact(texto, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtExact))
        {
            date = DateOnly.FromDateTime(dtExact);
            return true;
        }

        if (DateOnly.TryParse(texto, EsArCulture, DateTimeStyles.AllowWhiteSpaces, out date))
            return true;

        return DateOnly.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date);
    }

    private static bool TryReadTime(IXLCell cell, out TimeOnly time)
    {
        var val = cell.Value;

        if (val.Type == XLDataType.TimeSpan)
            return TryFromTotalSeconds(val.GetTimeSpan().TotalSeconds, out time);

        if (val.Type == XLDataType.DateTime)
            return TryFromTotalSeconds(val.GetDateTime().TimeOfDay.TotalSeconds, out time);

        if (val.Type == XLDataType.Number)
        {
            double serial = val.GetNumber();
            if (!double.IsFinite(serial) || serial < 0d || serial >= 1d)
            {
                time = default;
                return false;
            }

            return TryFromTotalSeconds(serial * 86_400d, out time);
        }

        var texto = ObtenerTextoCelda(cell, val);
        if (string.IsNullOrWhiteSpace(texto))
        {
            time = default;
            return false;
        }

        if (TimeOnly.TryParseExact(texto, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
            return true;

        if (TimeOnly.TryParse(texto, EsArCulture, DateTimeStyles.AllowWhiteSpaces, out time))
            return true;

        return TimeOnly.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out time);
    }

    private static bool TryFromTotalSeconds(double totalSeconds, out TimeOnly time)
    {
        if (!double.IsFinite(totalSeconds) || totalSeconds < 0d)
        {
            time = default;
            return false;
        }

        long roundedSeconds = (long)Math.Round(totalSeconds, MidpointRounding.AwayFromZero);
        if (roundedSeconds < 0 || roundedSeconds >= 86_400)
        {
            time = default;
            return false;
        }

        time = TimeOnly.FromTimeSpan(TimeSpan.FromSeconds(roundedSeconds));
        return true;
    }
}
