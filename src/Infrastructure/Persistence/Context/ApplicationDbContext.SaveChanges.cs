using Infrastructure.Persistence.Conventions;

namespace Infrastructure.Persistence.Context;

public partial class ApplicationDbContext
{
    public override int SaveChanges()
    {
        DatabaseConventions.PrepareDeleteOperations(
            _currentActorService,
            this);

        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        DatabaseConventions.PrepareDeleteOperations(
            _currentActorService,
            this);

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        DatabaseConventions.PrepareDeleteOperations(
            _currentActorService,
            this);

        return base.SaveChangesAsync(cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        DatabaseConventions.PrepareDeleteOperations(
            _currentActorService,
            this);

        return base.SaveChangesAsync(
            acceptAllChangesOnSuccess,
            cancellationToken);
    }
}
