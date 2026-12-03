using InfusionesLitoral.Application.Common;
using InfusionesLitoral.Application.DTOs;
using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Domain.Entities;
using InfusionesLitoral.Domain.Exceptions;

namespace InfusionesLitoral.Application.Services;

public interface IFeriadoService
{
    Task<IReadOnlyList<FeriadoDto>> ListarPorAnioAsync(int? anio = null, CancellationToken ct = default);
    Task<Result<FeriadoDto>> CrearAsync(CrearFeriadoDto dto, CancellationToken ct = default);
    Task<Result> EliminarAsync(int id, CancellationToken ct = default);
}

public class FeriadoService : IFeriadoService
{
    private readonly IUnitOfWork _uow;

    public FeriadoService(IUnitOfWork uow)
    {
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
    }

    public async Task<IReadOnlyList<FeriadoDto>> ListarPorAnioAsync(int? anio = null, CancellationToken ct = default)
    {
        var feriados = await _uow.Feriados.GetAllAsync(anio, ct);
        return feriados.Select(MapToDto).ToList();
    }

    public async Task<Result<FeriadoDto>> CrearAsync(CrearFeriadoDto dto, CancellationToken ct = default)
    {
        if (dto is null)
            return Result<FeriadoDto>.Failure("Los datos del feriado son obligatorios.");

        try
        {
            var feriado = new Feriado(dto.Fecha, dto.Descripcion);

            if (await _uow.Feriados.ExistsByFechaAsync(feriado.Fecha, ct))
                return Result<FeriadoDto>.Failure("Ya existe un feriado registrado para esa fecha.");

            await _uow.Feriados.AddAsync(feriado, ct);
            await _uow.SaveChangesAsync(ct);

            return Result<FeriadoDto>.Success(MapToDto(feriado));
        }
        catch (DomainException ex)
        {
            return Result<FeriadoDto>.Failure(ex.Message);
        }
    }

    public async Task<Result> EliminarAsync(int id, CancellationToken ct = default)
    {
        var feriado = await _uow.Feriados.GetByIdAsync(id, ct);
        if (feriado is null)
            return Result.Failure("No se encontró el feriado especificado.");

        _uow.Feriados.Delete(feriado);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    private static FeriadoDto MapToDto(Feriado feriado)
        => new(feriado.Id, feriado.Fecha, feriado.Descripcion);
}
