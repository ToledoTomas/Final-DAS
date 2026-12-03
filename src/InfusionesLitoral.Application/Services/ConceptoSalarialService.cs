using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Application.Services;

public interface IConceptoSalarialService
{
    Task<IReadOnlyList<ConceptoSalarialDto>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task<IReadOnlyList<ConceptoSalarialDto>> ListarNoGlobalesActivosAsync(CancellationToken ct = default);
    Task<Result<ConceptoSalarialDto>> CrearAsync(CrearConceptoDto dto, CancellationToken ct = default);
    Task<Result<ConceptoSalarialDto>> ActualizarAsync(ActualizarConceptoDto dto, CancellationToken ct = default);
    Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default);
}

public class ConceptoSalarialService : IConceptoSalarialService
{
    private readonly IUnitOfWork _uow;

    public ConceptoSalarialService(IUnitOfWork uow)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
    }

    public async Task<IReadOnlyList<ConceptoSalarialDto>> ListarAsync(
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        var conceptos = await _uow.ConceptosSalariales.GetAllAsync(soloActivos, ct);
        return conceptos.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<ConceptoSalarialDto>> ListarNoGlobalesActivosAsync(CancellationToken ct = default)
    {
        var conceptos = await _uow.ConceptosSalariales.GetNoGlobalesActivosAsync(ct);
        return conceptos.Select(MapToDto).ToList();
    }

    public async Task<Result<ConceptoSalarialDto>> CrearAsync(CrearConceptoDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<ConceptoSalarialDto>.Failure("Los datos del concepto salarial son obligatorios.");

        try
        {
            var concepto = new ConceptoSalarial(
                dto.Nombre,
                dto.Tipo,
                dto.TipoCalculo,
                dto.Valor,
                dto.EsGlobal);

            if (await _uow.ConceptosSalariales.ExistsByNombreAsync(concepto.Nombre, null, ct))
                return Result<ConceptoSalarialDto>.Failure("Ya existe un concepto salarial con ese nombre.");

            await _uow.ConceptosSalariales.AddAsync(concepto, ct);
            await _uow.SaveChangesAsync(ct);

            return Result<ConceptoSalarialDto>.Success(MapToDto(concepto));
        }
        catch (DomainException ex)
        {
            return Result<ConceptoSalarialDto>.Failure(ex.Message);
        }
    }

    public async Task<Result<ConceptoSalarialDto>> ActualizarAsync(
        ActualizarConceptoDto dto,
        CancellationToken ct = default)
    {
        if (dto is null)
            return Result<ConceptoSalarialDto>.Failure("Los datos del concepto salarial son obligatorios.");

        var concepto = await _uow.ConceptosSalariales.GetByIdAsync(dto.Id, ct);
        if (concepto is null)
            return Result<ConceptoSalarialDto>.Failure("No se encontró el concepto salarial especificado.");

        if (!string.IsNullOrWhiteSpace(dto.Nombre) &&
            await _uow.ConceptosSalariales.ExistsByNombreAsync(dto.Nombre, dto.Id, ct))
        {
            return Result<ConceptoSalarialDto>.Failure("Ya existe otro concepto salarial con ese nombre.");
        }

        try
        {
            concepto.Actualizar(dto.Nombre, dto.Tipo, dto.TipoCalculo, dto.Valor, dto.EsGlobal);
            _uow.ConceptosSalariales.Update(concepto);
            await _uow.SaveChangesAsync(ct);

            return Result<ConceptoSalarialDto>.Success(MapToDto(concepto));
        }
        catch (DomainException ex)
        {
            return Result<ConceptoSalarialDto>.Failure(ex.Message);
        }
    }

    public async Task<Result> CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default)
    {
        var concepto = await _uow.ConceptosSalariales.GetByIdAsync(id, ct);
        if (concepto is null)
            return Result.Failure("No se encontró el concepto salarial especificado.");

        if (activo)
            concepto.Activar();
        else
            concepto.Desactivar();

        _uow.ConceptosSalariales.Update(concepto);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    private static ConceptoSalarialDto MapToDto(ConceptoSalarial c)
        => new(c.Id, c.Nombre, c.Tipo, c.TipoCalculo, c.Valor, c.EsGlobal, c.Activo);
}
