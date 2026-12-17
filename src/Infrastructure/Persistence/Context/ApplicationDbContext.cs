using Application.Interfaces;
using Domain.Entities;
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
            DatabaseConventions.PrepareDeleteOperations(GetRequiredActorService(), this);
            return base.SaveChanges();
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            DatabaseConventions.PrepareDeleteOperations(GetRequiredActorService(), this);
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            DatabaseConventions.PrepareDeleteOperations(GetRequiredActorService(), this);
            return base.SaveChangesAsync(cancellationToken);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            DatabaseConventions.PrepareDeleteOperations(GetRequiredActorService(), this);
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private ICurrentActorService GetRequiredActorService()
        {
            return _currentActorService ?? throw new InvalidOperationException(
                "An actor service is required to audit soft deletions.");
        }
    }
}
