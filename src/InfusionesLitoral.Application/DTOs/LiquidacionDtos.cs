using InfusionesLitoral.Domain.Enums;

namespace InfusionesLitoral.Application.DTOs;

public record EstadoEmpleadoPeriodoDto(
    int EmpleadoId,
    int Legajo,
    string NombreCompleto,
    string AreaNombre,
    string RolNombre,
    decimal SueldoBase,
    bool YaLiquidado,
    int CantidadAsistencias);

public record ProcesarLiquidacionRequestDto(
    int Anio,
    int Mes,
    IReadOnlyList<int> EmpleadoIds);

public record LiquidacionResumenDto(
    int Id,
    int EmpleadoId,
    int Legajo,
    string EmpleadoNombreCompleto,
    int Anio,
    int Mes,
    DateTime FechaLiquidacion,
    string AreaNombre,
    string RolNombre,
    decimal SueldoBase,
    decimal TotalAdicionales,
    decimal TotalHorasExtras,
    decimal TotalDeducciones,
    decimal TotalDescuentosDemoras,
    decimal SueldoNeto);

public record LiquidacionDetalleLineaDto(
    int Id,
    string Descripcion,
    CategoriaDetalleLiquidacion Categoria,
    decimal? Cantidad,
    decimal? ValorUnitario,
    decimal Importe,
    int? ConceptoSalarialId);

public record LiquidacionDetalleCompletoDto(
    int Id,
    int EmpleadoId,
    int Legajo,
    string Dni,
    string EmpleadoNombreCompleto,
    int Anio,
    int Mes,
    DateTime FechaLiquidacion,
    string AreaNombre,
    string RolNombre,
    decimal SueldoBase,
    decimal TotalAdicionales,
    decimal TotalHorasExtras,
    decimal TotalDeducciones,
    decimal TotalDescuentosDemoras,
    decimal SueldoNeto,
    IReadOnlyList<LiquidacionDetalleLineaDto> Detalles);

public record ResultadoLiquidacionLoteDto(
    int CantidadLiquidadas,
    IReadOnlyList<LiquidacionResumenDto> Liquidaciones,
    IReadOnlyList<string> Advertencias);
