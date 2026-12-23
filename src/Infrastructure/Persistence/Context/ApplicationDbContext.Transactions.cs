using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Context;

public partial class ApplicationDbContext
{
    public async Task BeginTransactionAsync(
        IsolationLevel isolationLevel,
        CancellationToken cancellationToken)
    {
        if (_currentTransaction is not null)
            throw new InvalidOperationException(
                "A transaction is already active.");

        _currentTransaction =
            await Database.BeginTransactionAsync(
                isolationLevel,
                cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken)
    {
        if (_currentTransaction is null)
            throw new InvalidOperationException(
                "There is no active transaction.");

        try
        {
            await _currentTransaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken)
    {
        if (_currentTransaction is null)
            return;

        try
        {
            await _currentTransaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            await _currentTransaction.DisposeAsync();
            _currentTransaction = null;
        }
    }
}
