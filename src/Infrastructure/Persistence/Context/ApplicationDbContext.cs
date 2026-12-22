using Application.Interfaces.Repositories;
using Application.Interfaces.Services;
using Domain.Entities;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TaskEntity = Domain.Entities.Task;

namespace Infrastructure.Persistence.Context
{
    public partial class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>, IUnitOfWork
    {
        private readonly ICurrentActorService? _currentActorService;
        private IDbContextTransaction? _currentTransaction;

        public DbSet<Organization> Organizations => Set<Organization>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Opportunity> Opportunities => Set<Opportunity>();
        public DbSet<PipelineStage> PipelineStages => Set<PipelineStage>();
        public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
        public DbSet<OrganizationRole> OrganizationRoles => Set<OrganizationRole>();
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


    }
}
