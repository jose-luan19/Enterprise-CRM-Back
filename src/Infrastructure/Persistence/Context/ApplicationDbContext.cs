using Application.Interfaces;
using Domain.Entities;
using Domain.Entities.AbstractEntities;
using Domain.Interfaces;
using Infrastructure.Identity;
using Infrastructure.Persistence.Conventions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TaskEntity = Domain.Entities.Task;

namespace Infrastructure.Persistence.Context
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
    {
        private readonly ICurrentActorService? _currentActorService;

        public DbSet<Organization> Organizations => Set<Organization>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Opportunity> Opportunities => Set<Opportunity>();
        public DbSet<PipelineStage> PipelineStages => Set<PipelineStage>();
        public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
        public DbSet<OrganizationInvitation> OrganizationInvitations => Set<OrganizationInvitation>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<TaskEntity> Tasks => Set<TaskEntity>();
        public DbSet<Activity> Activities => Set<Activity>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options,
            ICurrentActorService currentActorService) : base(options)
        {
            _currentActorService = currentActorService;
        }

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        protected ApplicationDbContext()
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
            DatabaseConventions.Apply(modelBuilder);

            modelBuilder.Entity<ApplicationUser>()
                .ToTable("AspNetUsers", "identity");

            modelBuilder.Entity<IdentityRole<Guid>>()
                .ToTable("AspNetRoles", "identity");

            modelBuilder.Entity<IdentityUserRole<Guid>>()
                .ToTable("AspNetUserRole", "identity");

            modelBuilder.Entity<IdentityUserClaim<Guid>>()
                .ToTable("AspNetUserClaim", "identity");

            modelBuilder.Entity<IdentityUserLogin<Guid>>()
                .ToTable("AspNetUserLogin", "identity");

            modelBuilder.Entity<IdentityRoleClaim<Guid>>()
                .ToTable("AspNetRoleClaim", "identity");

            modelBuilder.Entity<IdentityUserToken<Guid>>()
                .ToTable("AspNetUserTokens", "identity");
   
        }

        public override int SaveChanges()
        {
            PrepareDeleteOperations();
            return base.SaveChanges();
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            PrepareDeleteOperations();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            PrepareDeleteOperations();
            return base.SaveChangesAsync(cancellationToken);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            PrepareDeleteOperations();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void PrepareDeleteOperations()
        {
            var modifiedAuditLog = ChangeTracker.Entries<AuditLog>()
                .FirstOrDefault(entry => entry.State == EntityState.Modified);

            if (modifiedAuditLog is not null)
            {
                throw new InvalidOperationException(
                    "Audit log records cannot be modified by normal application operations.");
            }

            var deletedEntries = ChangeTracker.Entries()
                .Where(entry => entry.State == EntityState.Deleted)
                .ToList();

            foreach (var entry in deletedEntries)
            {
                if (entry.Entity is ISoftDeletable softDeletable)
                {
                    var actor = (_currentActorService ?? throw new InvalidOperationException(
                        "An actor service is required to audit soft deletions."))
                        .GetRequiredActor();
                    var deletedAt = DateTime.UtcNow;
                    var organizationId = GetOrganizationId(entry.Entity);

                    softDeletable.SoftDelete(deletedAt, actor.UserId);
                    entry.State = EntityState.Modified;
                    AuditLogs.Add(new AuditLog(
                        organizationId,
                        actor.UserId,
                        actor.Type,
                        entry.Entity.GetType().Name,
                        GetEntityId(entry.Entity),
                        "SoftDeleted"));
                }
                else if (entry.Entity is RefreshToken)
                {
                    continue;
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Physical deletion of '{entry.Entity.GetType().Name}' is not allowed by the application deletion policy.");
                }
            }
        }

        private static Guid GetOrganizationId(object entity)
        {
            return entity switch
            {
                Customer customer => customer.OrganizationId,
                Opportunity opportunity => opportunity.OrganizationId,
                Domain.Entities.Task task => task.OrganizationId,
                _ => throw new InvalidOperationException(
                    $"Soft-deletable entity '{entity.GetType().Name}' has no organization audit mapping.")
            };
        }

        private static Guid GetEntityId(object entity)
        {
            return entity is BaseEntity baseEntity
                ? baseEntity.Id
                : throw new InvalidOperationException(
                    $"Soft-deletable entity '{entity.GetType().Name}' has no base entity identifier.");
        }
    }
}
