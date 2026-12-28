using Application.Exceptions;
using Application.Features.Organizations.AcceptInvitation.Commands;
using Application.Features.Organizations.AcceptInvitation.Validators;
using Application.Interfaces.Authentication;
using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Application.Models.Organizations;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Services.Organizations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Task = System.Threading.Tasks.Task;

namespace IntegrationTests.Application.Features.Organizations.AcceptInvitation.Commands;

public sealed class AcceptInvitationCommandHandlerTests
{
    [Fact]
    public async Task Handle_ValidInvitationForNewUser_CreatesAccountMembershipAndAcceptsInvitation()
    {
        await using var fixture = await Fixture.CreateAsync();
        var token = "invite-token-" + Guid.NewGuid().ToString("N");
        var command = new AcceptInvitationCommand(token, "Casey", "Jones", "Strong1!");
        await fixture.SeedInvitationAsync(token, "invitee@example.test", OrganizationRoleTypeEnum.Viewer);

        var validation = await fixture.ValidateAsync(command);
        Assert.True(validation.IsValid);

        var result = await fixture.HandleAsync(command);

        Assert.True(result.UserCreated);
        Assert.Equal(fixture.OrganizationId, result.OrganizationId);

        using var verifyScope = fixture.CreateScope();
        var context = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await context.Users.SingleAsync(item => item.Email == "invitee@example.test", TestContext.Current.CancellationToken);
        Assert.Equal(user.Id, result.UserId);
        Assert.Equal("Casey", user.FirstName);
        Assert.Equal("Jones", user.LastName);

        var membership = Assert.Single(await context.OrganizationMembers
            .Where(member => member.OrganizationId == fixture.OrganizationId)
            .ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(user.Id, membership.UserId);
        Assert.Equal(OrganizationRoleTypeEnum.Viewer, membership.OrganizationRoleId);
        Assert.Equal(MembershipStatusEnum.Active, membership.Status);

        var invitation = await context.OrganizationInvitations.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(InvitationStatusEnum.Accepted, invitation.Status);
        Assert.NotNull(invitation.AcceptedAt);

        fixture.Emails.Verify(item => item.SendConfirmationAsync(
            user.Id, It.IsAny<CancellationToken>()), Times.Once);

        // Replaying the same invitation token fails and rolls back cleanly without duplicating data or emails.
        var replayException = await Assert.ThrowsAsync<BusinessConflictException>(() =>
            fixture.HandleAsync(command));
        Assert.Equal("invitation_unavailable", replayException.Code);

        using var replayVerifyScope = fixture.CreateScope();
        var replayContext = replayVerifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await replayContext.OrganizationMembers.CountAsync(TestContext.Current.CancellationToken));
        fixture.Emails.Verify(item => item.SendConfirmationAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_AuthenticatedExistingUserWithMatchingEmail_AcceptsWithoutCreatingNewUser()
    {
        await using var fixture = await Fixture.CreateAsync();
        var token = "existing-user-token-" + Guid.NewGuid().ToString("N");
        const string email = "existing@example.test";
        await fixture.SeedInvitationAsync(token, email, OrganizationRoleTypeEnum.Sales);

        Guid existingUserId;
        using (var seedScope = fixture.CreateScope())
        {
            var userManager = seedScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var existingUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                FirstName = "Existing",
                LastName = "Person"
            };
            var createResult = await userManager.CreateAsync(existingUser, "Strong1!");
            Assert.True(createResult.Succeeded);
            existingUserId = existingUser.Id;
        }

        fixture.CurrentUser.SetupGet(item => item.UserId).Returns(existingUserId);
        fixture.CurrentUser.SetupGet(item => item.Email).Returns(email);

        var result = await fixture.HandleAsync(new AcceptInvitationCommand(token, null, null, null));

        Assert.False(result.UserCreated);
        Assert.Equal(existingUserId, result.UserId);

        using var verifyScope = fixture.CreateScope();
        var verifyContext = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await verifyContext.Users.CountAsync(user => user.Email == email, TestContext.Current.CancellationToken));
        var membership = Assert.Single(await verifyContext.OrganizationMembers
            .Where(member => member.UserId == existingUserId)
            .ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(OrganizationRoleTypeEnum.Sales, membership.OrganizationRoleId);
        fixture.Emails.Verify(item => item.SendConfirmationAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenAuthenticatedUserDoesNotMatchInvitation_RollsBackAndKeepsInvitationPending()
    {
        await using var fixture = await Fixture.CreateAsync();
        var token = "mismatch-token-" + Guid.NewGuid().ToString("N");
        await fixture.SeedInvitationAsync(token, "second@example.test", OrganizationRoleTypeEnum.Sales);

        fixture.CurrentUser.SetupGet(item => item.UserId).Returns(Guid.NewGuid());
        fixture.CurrentUser.SetupGet(item => item.Email).Returns("different@example.test");

        var mismatch = await Assert.ThrowsAsync<BusinessConflictException>(() =>
            fixture.HandleAsync(new AcceptInvitationCommand(token, null, null, null)));

        Assert.Equal("invitation_email_mismatch", mismatch.Code);
        using var verifyScope = fixture.CreateScope();
        var context = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var pendingInvitation = await context.OrganizationInvitations.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(InvitationStatusEnum.Pending, pendingInvitation.Status);
        Assert.False(await context.OrganizationMembers.AnyAsync(TestContext.Current.CancellationToken));
        fixture.Emails.Verify(item => item.SendConfirmationAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _provider;
        private readonly Guid _creatorUserId = Guid.NewGuid();

        public Guid OrganizationId { get; private set; }
        public Mock<IEmailConfirmationService> Emails { get; }
        public Mock<ICurrentUserContext> CurrentUser { get; }

        private Fixture(
            SqliteConnection connection,
            ServiceProvider provider,
            Mock<IEmailConfirmationService> emails,
            Mock<ICurrentUserContext> currentUser)
        {
            _connection = connection;
            _provider = provider;
            Emails = emails;
            CurrentUser = currentUser;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);

            var emails = new Mock<IEmailConfirmationService>();
            var currentUser = new Mock<ICurrentUserContext>();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddHttpContextAccessor();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
            services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            services.AddScoped(typeof(IBaseRepository<>), typeof(BaseRepository<>));
            services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ApplicationDbContext>());
            services.AddScoped<IOrganizationInvitationAcceptanceService, OrganizationInvitationAcceptanceService>();
            services.AddScoped<AcceptInvitationCommandHandler>();
            services.AddScoped<AcceptInvitationCommandValidator>();
            services.AddSingleton<IEmailConfirmationService>(emails.Object);
            services.AddSingleton<ICurrentUserContext>(currentUser.Object);

            emails.Setup(x => x.SendConfirmationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var provider = services.BuildServiceProvider();
            return new Fixture(connection, provider, emails, currentUser);
        }

        public IServiceScope CreateScope() => _provider.CreateScope();

        public async Task<FluentValidation.Results.ValidationResult> ValidateAsync(AcceptInvitationCommand command)
        {
            using var scope = CreateScope();
            var validator = scope.ServiceProvider.GetRequiredService<AcceptInvitationCommandValidator>();
            return await validator.ValidateAsync(command, TestContext.Current.CancellationToken);
        }

        public async Task<InvitationAcceptanceResult> HandleAsync(AcceptInvitationCommand command)
        {
            using var scope = CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<AcceptInvitationCommandHandler>();
            return await handler.Handle(command, TestContext.Current.CancellationToken);
        }

        public async Task SeedInvitationAsync(string token, string email, OrganizationRoleTypeEnum roleId)
        {
            using var scope = CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ct = TestContext.Current.CancellationToken;

            if (OrganizationId == Guid.Empty)
            {
                await context.Database.EnsureCreatedAsync(ct);
            }

            if (!await context.OrganizationRoles.AnyAsync(item => item.Id == roleId, ct))
            {
                context.OrganizationRoles.Add(CreateRole(roleId));
                await context.SaveChangesAsync(ct);
            }

            if (OrganizationId == Guid.Empty)
            {
                var organization = new Organization("Invite Org", "INV-ORG-" + Guid.NewGuid().ToString("N")[..8], null);
                var creator = new ApplicationUser
                {
                    Id = _creatorUserId,
                    UserName = $"creator-{Guid.NewGuid():N}@example.test",
                    Email = $"creator-{Guid.NewGuid():N}@example.test",
                    FirstName = "Creator",
                    LastName = "User"
                };
                context.Organizations.Add(organization);
                context.Users.Add(creator);
                OrganizationId = organization.Id;
                await context.SaveChangesAsync(ct);
            }

            var invitation = new OrganizationInvitation(
                OrganizationId, _creatorUserId, roleId, email, token, DateTime.UtcNow.AddDays(1));
            context.OrganizationInvitations.Add(invitation);
            await context.SaveChangesAsync(ct);
        }

        public async ValueTask DisposeAsync()
        {
            await _provider.DisposeAsync();
            await _connection.DisposeAsync();
        }

        private static OrganizationRole CreateRole(OrganizationRoleTypeEnum roleId)
        {
            var role = (OrganizationRole)Activator.CreateInstance(typeof(OrganizationRole), nonPublic: true)!;
            typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Id))!.SetValue(role, roleId);
            typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Code))!.SetValue(role, roleId.ToString().ToUpperInvariant());
            typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Name))!.SetValue(role, roleId.ToString());
            typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Description))!.SetValue(role, roleId.ToString());
            typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.IsActive))!.SetValue(role, true);
            return role;
        }
    }
}
