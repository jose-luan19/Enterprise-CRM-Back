using Application.Exceptions;
using Application.Interfaces.Context;
using Application.Interfaces.Services;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Task = System.Threading.Tasks.Task;

namespace IntegrationTests;

public sealed class OrganizationOnboardingTests
{
    [Fact]
    public async Task CreatingOrganization_CreatesOwnerMembership()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");

        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Owner Organization", "ORG-OWNER", null, CancellationToken.None);

        var membership = await database.Context.OrganizationMembers
            .SingleAsync(member => member.OrganizationId == organization.Id && member.UserId == owner.Id, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(OrganizationRoleType.Owner, membership.OrganizationRoleId);
        Assert.Equal(MembershipStatusEnum.Active, membership.Status);
    }

    [Fact]
    public async Task MembershipIsCreatedOnlyAfterInvitationAcceptance_AndUsesInvitedRole()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Invited Organization", "ORG-INVITED", null, CancellationToken.None);
        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Sales, "new-user@example.com",
            DateTime.UtcNow.AddHours(1), CancellationToken.None);

        Assert.Empty(await database.Context.OrganizationMembers
            .Where(member => member.OrganizationId == organization.Id && member.UserId != owner.Id)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken));

        var acceptedMembership = await database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, "New", "User", "ValidPassword123!", CancellationToken.None);

        Assert.Equal(OrganizationRoleType.Sales, acceptedMembership.OrganizationRoleId);
        Assert.Equal(MembershipStatusEnum.Active, acceptedMembership.Status);
        Assert.Equal(invitation.Invitation.Id,
            (await database.Context.OrganizationInvitations.SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).Id);
        Assert.Equal(InvitationStatusEnum.Accepted, invitation.Invitation.Status);
        Assert.Equal("new-user@example.com", (await database.UserManager.FindByIdAsync(
            acceptedMembership.UserId.ToString()))!.Email);
        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None));
    }

    [Fact]
    public async Task AcceptingInvitation_ReusesExistingUser()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var existingUser = await database.CreateUserAsync("existing@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Existing User Organization", "ORG-EXISTING", null, CancellationToken.None);
        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Manager, existingUser.Email!,
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        database.CurrentUserContext.UserId = existingUser.Id;
        database.CurrentUserContext.Email = existingUser.Email;

        var membership = await database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None);

        Assert.Equal(existingUser.Id, membership.UserId);
        Assert.Equal(OrganizationRoleType.Manager, membership.OrganizationRoleId);
        Assert.Equal(2, await database.UserManager.Users.CountAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExistingInviteeCannotAcceptInvitationWithoutAuthentication()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var existingUser = await database.CreateUserAsync("existing@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Authenticated Invite Organization", "ORG-AUTH-INVITE", null, CancellationToken.None);
        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Viewer, existingUser.Email!,
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        
        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None));
        Assert.Equal(InvitationStatusEnum.Pending, invitation.Invitation.Status);
        Assert.Empty(await database.Context.OrganizationMembers
            .Where(member => member.OrganizationId == organization.Id && member.UserId == existingUser.Id)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExistingInviteeCannotBeImpersonatedByAnotherAuthenticatedAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var invitedUser = await database.CreateUserAsync("invited@example.com");
        var otherUser = await database.CreateUserAsync("other@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Impersonation Organization", "ORG-IMPERSONATION", null, CancellationToken.None);
        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Viewer, invitedUser.Email!,
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        database.CurrentUserContext.UserId = otherUser.Id;
        database.CurrentUserContext.Email = otherUser.Email;

        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None));
        Assert.Equal(InvitationStatusEnum.Pending, invitation.Invitation.Status);
        Assert.Empty(await database.Context.OrganizationMembers
            .Where(member => member.OrganizationId == organization.Id && member.UserId == invitedUser.Id)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExistingInviteeCannotAcceptInvitationWhenAuthenticatedEmailDiffers()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var invitedUser = await database.CreateUserAsync("invited@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Email Mismatch Organization", "ORG-EMAIL-MISMATCH", null, CancellationToken.None);
        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Viewer, invitedUser.Email!,
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        database.CurrentUserContext.UserId = invitedUser.Id;
        database.CurrentUserContext.Email = "different@example.com";

        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None));
        Assert.Equal(InvitationStatusEnum.Pending, invitation.Invitation.Status);
        Assert.Empty(await database.Context.OrganizationMembers
            .Where(member => member.OrganizationId == organization.Id && member.UserId == invitedUser.Id)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RemovedMembership_IsReactivatedWithInvitationRoleAndOriginalJoinTime()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var invitedUser = await database.CreateUserAsync("removed@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Reactivation Organization", "ORG-REACTIVATE", null, CancellationToken.None);
        var originalJoinTime = new DateTime(2021, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        var oldMembership = new OrganizationMember(
            organization.Id, invitedUser.Id, OrganizationRoleType.Viewer, originalJoinTime);
        oldMembership.Remove();
        database.Context.OrganizationMembers.Add(oldMembership);
        await database.Context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Admin, invitedUser.Email!,
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        database.CurrentUserContext.UserId = invitedUser.Id;
        database.CurrentUserContext.Email = invitedUser.Email;
        var reactivated = await database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None);

        Assert.Same(oldMembership, reactivated);
        Assert.Equal(OrganizationRoleType.Admin, reactivated.OrganizationRoleId);
        Assert.Equal(MembershipStatusEnum.Active, reactivated.Status);
        Assert.Equal(originalJoinTime, reactivated.JoinedAt);
        Assert.Equal(2, await database.Context.OrganizationMembers
            .CountAsync(member => member.OrganizationId == organization.Id, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExpiredAndRevokedInvitations_CannotBeAccepted()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Invalid Invitation Organization", "ORG-INVALID-INVITE", null, CancellationToken.None);
        var expiredInvitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Viewer, "expired@example.com",
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        database.Context.Entry(expiredInvitation.Invitation)
            .Property(invitation => invitation.ExpiresAt).CurrentValue = DateTime.UtcNow.AddSeconds(-1);
        await database.Context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var revokedInvitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Viewer, "revoked@example.com",
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        revokedInvitation.Invitation.Revoke();
        await database.Context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            expiredInvitation.Token, "Expired", "User", "ValidPassword123!", CancellationToken.None));
        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            revokedInvitation.Token, "Revoked", "User", "ValidPassword123!", CancellationToken.None));
        Assert.Empty(await database.Context.OrganizationMembers
            .Where(member => member.OrganizationId == organization.Id && member.UserId != owner.Id)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DuplicateMembershipAcceptance_IsRejectedWithoutCreatingAnotherMembership()
    {
        await using var database = await TestDatabase.CreateAsync();
        var owner = await database.CreateUserAsync("owner@example.com");
        var invitedUser = await database.CreateUserAsync("active-member@example.com");
        var organization = await database.OnboardingService.CreateOrganizationAsync(
            owner.Id, "Duplicate Organization", "ORG-DUPLICATE", null, CancellationToken.None);
        database.Context.OrganizationMembers.Add(new OrganizationMember(
            organization.Id, invitedUser.Id, OrganizationRoleType.Viewer, DateTime.UtcNow));
        await database.Context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var invitation = await database.OnboardingService.CreateInvitationAsync(
            owner.Id, organization.Id, OrganizationRoleType.Sales, invitedUser.Email!,
            DateTime.UtcNow.AddHours(1), CancellationToken.None);
        database.CurrentUserContext.UserId = invitedUser.Id;
        database.CurrentUserContext.Email = invitedUser.Email;

        await Assert.ThrowsAsync<BusinessConflictException>(() => database.OnboardingService.AcceptInvitationAsync(
            invitation.Token, null, null, null, CancellationToken.None));
        Assert.Equal(2, await database.Context.OrganizationMembers
            .CountAsync(member => member.OrganizationId == organization.Id, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DirectSelfServiceJoinCommandDoesNotExist()
    {
        var joinCommandType = typeof(IOrganizationOnboardingService).Assembly
            .GetTypes()
            .SingleOrDefault(type => type.Name == "JoinOrganizationCommand");

        Assert.Null(joinCommandType);
    }

    private sealed class TestCurrentUserContext : ICurrentUserContext
    {
        public Guid? UserId { get; set; }
        public string? Email { get; set; }
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _provider;
        private readonly IServiceScope _scope;

        private TestDatabase(SqliteConnection connection, ServiceProvider provider, IServiceScope scope)
        {
            _connection = connection;
            _provider = provider;
            _scope = scope;
            Context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            UserManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            OnboardingService = scope.ServiceProvider.GetRequiredService<IOrganizationOnboardingService>();
        }

        public ApplicationDbContext Context { get; }
        public UserManager<ApplicationUser> UserManager { get; }
        public IOrganizationOnboardingService OnboardingService { get; }
        public TestCurrentUserContext CurrentUserContext =>
            (TestCurrentUserContext)_scope.ServiceProvider.GetRequiredService<ICurrentUserContext>();

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
            var currentUserContext = new TestCurrentUserContext();
            services.AddSingleton<ICurrentUserContext>(currentUserContext);
            services.AddIdentityCore<ApplicationUser>(options =>
                {
                    options.Password.RequiredLength = 8;
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = true;
                })
                .AddRoles<IdentityRole<Guid>>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            services.AddScoped<IOrganizationOnboardingService, OrganizationOnboardingService>();

            var provider = services.BuildServiceProvider();
            var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.EnsureCreatedAsync();
            return new TestDatabase(connection, provider, scope);
        }

        public async Task<ApplicationUser> CreateUserAsync(string email)
        {
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = "Test",
                LastName = "User"
            };
            var result = await UserManager.CreateAsync(user, "ValidPassword123!");
            Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
            return user;
        }

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await _provider.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
