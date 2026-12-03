using InfusionesLitoral.Application.Interfaces;
using InfusionesLitoral.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore.Storage;

namespace InfusionesLitoral.Infrastructure.Persistence;

/// <summary>
/// Coordina repositorios EF Core y transacciones explícitas sobre un mismo <see cref="AppDbContext"/>.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork, IDisposable, IAsyncDisposable
{
    private readonly AppDbContext _db;
    private IDbContextTransaction? _currentTransaction;

    public IAreaRepository Areas { get; }
    public IRolRepository Roles { get; }
    public IEmpleadoRepository Empleados { get; }
    public IConceptoSalarialRepository ConceptosSalariales { get; }
    public IAsistenciaRepository Asistencias { get; }
    public IFeriadoRepository Feriados { get; }
    public ILiquidacionRepository Liquidaciones { get; }

    public UnitOfWork(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));

        Areas = new AreaRepository(_db);
        Roles = new RolRepository(_db);
        Empleados = new EmpleadoRepository(_db);
        ConceptosSalariales = new ConceptoSalarialRepository(_db);
        Asistencias = new AsistenciaRepository(_db);
        Feriados = new FeriadoRepository(_db);
        Liquidaciones = new LiquidacionRepository(_db);
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _db.SaveChangesAsync(ct);

    public async Task BeginTransactionAsync(CancellationToken ct = default)
    {
        if (_currentTransaction is not null)
            throw new InvalidOperationException("Ya existe una transacción activa en este UnitOfWork.");

        _currentTransaction = await _db.Database.BeginTransactionAsync(ct);
    }

    public async Task CommitTransactionAsync(CancellationToken ct = default)
    {
        if (_currentTransaction is null)
            return;

        try
        {
            await _db.SaveChangesAsync(ct);
            await _currentTransaction.CommitAsync(ct);
        }
        finally
        {
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken ct = default)
    {
        if (_currentTransaction is null)
            return;

        try
        {
            await _currentTransaction.RollbackAsync(ct);
        }
        finally
        {
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
            _db.ChangeTracker.Clear();
        }
    }

    public void Dispose()
    {
        _currentTransaction?.Dispose();
        _currentTransaction = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_currentTransaction is not null)
        {
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }
    }
}
