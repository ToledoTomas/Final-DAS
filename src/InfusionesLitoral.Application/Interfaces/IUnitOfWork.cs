namespace InfusionesLitoral.Application.Interfaces;

public interface IUnitOfWork
{
    IAreaRepository Areas { get; }
    IRolRepository Roles { get; }
    IEmpleadoRepository Empleados { get; }
    IConceptoSalarialRepository ConceptosSalariales { get; }
    IAsistenciaRepository Asistencias { get; }
    IFeriadoRepository Feriados { get; }
    ILiquidacionRepository Liquidaciones { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitTransactionAsync(CancellationToken ct = default);
    Task RollbackTransactionAsync(CancellationToken ct = default);
}
