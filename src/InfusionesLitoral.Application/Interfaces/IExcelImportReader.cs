using InfusionesLitoral.Application.DTOs;

namespace InfusionesLitoral.Application.Interfaces;

public interface IExcelImportReader
{
    ExcelImportData LeerArchivo(string rutaArchivo, bool leerEmpleados, bool leerAsistencias);
}
