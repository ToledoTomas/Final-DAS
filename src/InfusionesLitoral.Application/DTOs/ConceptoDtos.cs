using InfusionesLitoral.Domain.Enums;

namespace InfusionesLitoral.Application.DTOs;

public record ConceptoSalarialDto(
    int Id,
    string Nombre,
    TipoConcepto Tipo,
    TipoCalculoConcepto TipoCalculo,
    decimal Valor,
    bool EsGlobal,
    bool Activo);

public record CrearConceptoDto(
    string Nombre,
    TipoConcepto Tipo,
    TipoCalculoConcepto TipoCalculo,
    decimal Valor,
    bool EsGlobal);

public record ActualizarConceptoDto(
    int Id,
    string Nombre,
    TipoConcepto Tipo,
    TipoCalculoConcepto TipoCalculo,
    decimal Valor,
    bool EsGlobal);
