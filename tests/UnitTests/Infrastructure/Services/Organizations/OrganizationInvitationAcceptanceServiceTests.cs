using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using Application.Exceptions;
using Application.Interfaces.Authentication;
using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Application.Models.Organizations;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Infrastructure.Services.Organizations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Services.Organizations;

public sealed class OrganizationInvitationAcceptanceServiceTests
{
    [Fact]
    public async Task AcceptAsync_CreatesUserMembershipAndConfirmsEmail()
    {
        var fixture = new Fixture();
        var createdUserId = Guid.NewGuid();
        fixture.Users.Setup(x => x.FindByEmailAsync(fixture.Invitation.Email)).ReturnsAsync((ApplicationUser?)null);
        fixture.Users.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "ValidPassword1!"))
            .Callback<ApplicationUser, string>((user, _) => user.Id = createdUserId)
            .ReturnsAsync(IdentityResult.Success);
        fixture.Memberships.Setup(x => x.GetByFieldAsync(It.IsAny<Expression<Func<OrganizationMember, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((OrganizationMember?)null);

        var result = await fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, "Casey", "Jones", "ValidPassword1!"),
            TestContext.Current.CancellationToken);

        Assert.Equal(createdUserId, result.UserId);
        Assert.Equal(fixture.Organization.Id, result.OrganizationId);
        Assert.True(result.UserCreated);
        var membership = Assert.Single(fixture.AddedMemberships);
        Assert.Equal(createdUserId, membership.UserId);
        Assert.Equal(fixture.Organization.Id, membership.OrganizationId);
        Assert.Equal(InvitationStatusEnum.Accepted, fixture.Invitation.Status);
        fixture.EmailConfirmation.Verify(x => x.SendConfirmationAsync(createdUserId, TestContext.Current.CancellationToken), Times.Once);
        fixture.UnitOfWork.Verify(x => x.CommitTransactionAsync(TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsUnavailableInvitationAndRollsBack()
    {
        var fixture = new Fixture();
        fixture.Invitations.Setup(x => x.GetByFieldAsync(It.IsAny<Expression<Func<OrganizationInvitation, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((OrganizationInvitation?)null);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("invitation_unavailable", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsInactiveOrganization()
    {
        var fixture = new Fixture();
        fixture.Organization.Suspend();

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("organization_inactive", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsInvitationWhenAccountAlreadyExistsForAnonymousUser()
    {
        var fixture = new Fixture();
        fixture.Users.Setup(x => x.FindByEmailAsync(fixture.Invitation.Email))
            .ReturnsAsync(new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Casey", LastName = "Jones" });

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, "Casey", "Jones", "ValidPassword1!"), TestContext.Current.CancellationToken));

        Assert.Equal("invitation_account_exists", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsIdentityCreateFailure()
    {
        var fixture = new Fixture();
        fixture.Users.Setup(x => x.FindByEmailAsync(fixture.Invitation.Email)).ReturnsAsync((ApplicationUser?)null);
        fixture.Users.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "ValidPassword1!"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Password failed." }));

        var exception = await Assert.ThrowsAsync<IdentityOperationException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, "Casey", "Jones", "ValidPassword1!"), TestContext.Current.CancellationToken));

        Assert.Contains("Password failed.", exception.Errors);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsNullRequestAndBlankTokenBeforeTransaction()
    {
        var nullRequestFixture = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            nullRequestFixture.Service.AcceptAsync(null!, TestContext.Current.CancellationToken));
        nullRequestFixture.UnitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<IsolationLevel>(), It.IsAny<CancellationToken>()), Times.Never);

        var blankTokenFixture = new Fixture();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            blankTokenFixture.Service.AcceptAsync(
                new InvitationAcceptanceRequest(" ", null, null, null),
                TestContext.Current.CancellationToken));
        blankTokenFixture.UnitOfWork.Verify(
            x => x.BeginTransactionAsync(It.IsAny<IsolationLevel>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AcceptAsync_RejectsInvitationWithNonMatchingToken()
    {
        var fixture = new Fixture();

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest("different-token", null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("invitation_unavailable", exception.Code);
    }

    [Fact]
    public async Task AcceptAsync_RejectsMissingOrganization()
    {
        var fixture = new Fixture();
        fixture.Organizations.Setup(x => x.GetByIdAsync(
                fixture.Organization.Id,
                It.IsAny<Expression<Func<Organization, Guid>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Organization?)null);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("organization_inactive", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsMissingOrganizationRole()
    {
        var fixture = new Fixture();
        fixture.Roles.Setup(x => x.GetByIdAsync(
                fixture.Invitation.OrganizationRoleId,
                It.IsAny<Expression<Func<OrganizationRole, OrganizationRoleTypeEnum>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((OrganizationRole?)null);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("organization_role_inactive", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_RejectsInactiveOrganizationRole()
    {
        var fixture = new Fixture();
        fixture.Roles.Setup(x => x.GetByIdAsync(
                fixture.Invitation.OrganizationRoleId,
                It.IsAny<Expression<Func<OrganizationRole, OrganizationRoleTypeEnum>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRole(isActive: false));

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("organization_role_inactive", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Theory]
    [InlineData("missing_user")]
    [InlineData("different_user_id")]
    [InlineData("existing_normalized_email_mismatch")]
    [InlineData("authenticated_email_mismatch")]
    [InlineData("authenticated_null_email")]
    public async Task AcceptAsync_RejectsAuthenticatedEmailMismatch(string mismatchKind)
    {
        var fixture = new Fixture();
        var existingUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Casey",
            LastName = "Jones",
            Email = fixture.Invitation.Email,
            NormalizedEmail = fixture.Invitation.NormalizedEmail
        };
        ApplicationUser? foundUser = existingUser;
        var currentUserId = existingUser.Id;
        string? currentEmail = fixture.Invitation.Email;

        switch (mismatchKind)
        {
            case "missing_user":
                foundUser = null;
                break;
            case "different_user_id":
                currentUserId = Guid.NewGuid();
                break;
            case "existing_normalized_email_mismatch":
                existingUser.NormalizedEmail = "OTHER@EXAMPLE.TEST";
                break;
            case "authenticated_email_mismatch":
                currentEmail = "other@example.test";
                break;
            case "authenticated_null_email":
                currentEmail = null;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mismatchKind));
        }

        fixture.Users.Setup(x => x.FindByEmailAsync(fixture.Invitation.Email)).ReturnsAsync(foundUser);
        fixture.Users.Setup(x => x.NormalizeEmail(It.IsAny<string?>()))
            .Returns((string? email) => email?.Trim().ToUpperInvariant());
        fixture.CurrentUser.Setup(x => x.UserId).Returns(currentUserId);
        fixture.CurrentUser.Setup(x => x.Email).Returns(currentEmail);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("invitation_email_mismatch", exception.Code);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_AddsMembershipForAuthenticatedUserWithoutExistingMembership()
    {
        var fixture = new Fixture();
        var existingUser = SetupAuthenticatedUser(fixture);
        fixture.Memberships.Setup(x => x.GetByFieldAsync(
                It.IsAny<Expression<Func<OrganizationMember, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((OrganizationMember?)null);

        var result = await fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null),
            TestContext.Current.CancellationToken);

        Assert.False(result.UserCreated);
        Assert.Equal(existingUser.Id, result.UserId);
        Assert.Single(fixture.AddedMemberships);
        fixture.EmailConfirmation.Verify(
            x => x.SendConfirmationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(MembershipStatusEnum.Pending)]
    [InlineData(MembershipStatusEnum.Removed)]
    public async Task AcceptAsync_ReactivatesPendingOrRemovedMembership(MembershipStatusEnum initialStatus)
    {
        var fixture = new Fixture();
        var existingUser = SetupAuthenticatedUser(fixture);
        var membership = new OrganizationMember(
            fixture.Organization.Id,
            existingUser.Id,
            OrganizationRoleTypeEnum.Viewer,
            DateTime.UtcNow.AddDays(-3));
        typeof(OrganizationMember).GetProperty(nameof(OrganizationMember.Status))!
            .SetValue(membership, initialStatus);
        fixture.Memberships.Setup(x => x.GetByFieldAsync(
                It.IsAny<Expression<Func<OrganizationMember, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(membership);

        var result = await fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null),
            TestContext.Current.CancellationToken);

        Assert.False(result.UserCreated);
        Assert.Equal(existingUser.Id, result.UserId);
        Assert.Empty(fixture.AddedMemberships);
        Assert.Equal(MembershipStatusEnum.Active, membership.Status);
        Assert.Equal(fixture.Invitation.OrganizationRoleId, membership.OrganizationRoleId);
        Assert.Equal(InvitationStatusEnum.Accepted, fixture.Invitation.Status);
        fixture.UnitOfWork.Verify(x => x.CommitTransactionAsync(TestContext.Current.CancellationToken), Times.Once);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(MembershipStatusEnum.Active)]
    [InlineData(MembershipStatusEnum.Suspended)]
    public async Task AcceptAsync_RejectsExistingMembershipThatCannotBeReactivated(MembershipStatusEnum initialStatus)
    {
        var fixture = new Fixture();
        var existingUser = SetupAuthenticatedUser(fixture);
        var membership = new OrganizationMember(
            fixture.Organization.Id,
            existingUser.Id,
            OrganizationRoleTypeEnum.Viewer,
            DateTime.UtcNow.AddDays(-3));
        typeof(OrganizationMember).GetProperty(nameof(OrganizationMember.Status))!
            .SetValue(membership, initialStatus);
        fixture.Memberships.Setup(x => x.GetByFieldAsync(
                It.IsAny<Expression<Func<OrganizationMember, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(membership);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("membership_already_exists", exception.Code);
        Assert.Equal(initialStatus, membership.Status);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_DoesNotRollbackWhenPostCommitConfirmationEmailFails()
    {
        var fixture = new Fixture();
        fixture.Users.Setup(x => x.FindByEmailAsync(fixture.Invitation.Email)).ReturnsAsync((ApplicationUser?)null);
        fixture.Users.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "ValidPassword1!"))
            .ReturnsAsync(IdentityResult.Success);
        fixture.EmailConfirmation.Setup(x => x.SendConfirmationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Service.AcceptAsync(
            new InvitationAcceptanceRequest(fixture.Token, "Casey", "Jones", "ValidPassword1!"),
            TestContext.Current.CancellationToken));

        fixture.UnitOfWork.Verify(x => x.CommitTransactionAsync(TestContext.Current.CancellationToken), Times.Once);
        fixture.UnitOfWork.Verify(x => x.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ApplicationUser SetupAuthenticatedUser(Fixture fixture)
    {
        var existingUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Casey",
            LastName = "Jones",
            Email = fixture.Invitation.Email,
            NormalizedEmail = fixture.Invitation.NormalizedEmail,
            EmailConfirmed = true
        };
        fixture.Users.Setup(x => x.FindByEmailAsync(fixture.Invitation.Email)).ReturnsAsync(existingUser);
        fixture.Users.Setup(x => x.NormalizeEmail(It.IsAny<string?>()))
            .Returns((string? email) => email?.Trim().ToUpperInvariant());
        fixture.CurrentUser.Setup(x => x.UserId).Returns(existingUser.Id);
        fixture.CurrentUser.Setup(x => x.Email).Returns(fixture.Invitation.Email);
        return existingUser;
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            Organization = new Organization("Northwind", "DOC-1", null);
            Role = CreateActiveRole();
            OrganizationRoleTypeEnum roleId = OrganizationRoleTypeEnum.Owner;
            Token = "invitation-token";
            Invitation = new OrganizationInvitation(
                Organization.Id, Guid.NewGuid(), roleId, "casey@example.test", Token, DateTime.UtcNow.AddHours(1));
            Invitations.Setup(x => x.GetByFieldAsync(It.IsAny<Expression<Func<OrganizationInvitation, bool>>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Invitation);
            Organizations.Setup(x => x.GetByIdAsync(Organization.Id, It.IsAny<Expression<Func<Organization, Guid>>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Organization);
            Roles.Setup(x => x.GetByIdAsync(roleId, It.IsAny<Expression<Func<OrganizationRole, OrganizationRoleTypeEnum>>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Role);
            Memberships.Setup(x => x.AddAsync(It.IsAny<OrganizationMember>(), It.IsAny<CancellationToken>()))
                .Callback<OrganizationMember, CancellationToken>((member, _) => AddedMemberships.Add(member))
                .Returns(Task.CompletedTask);
            UnitOfWork.Setup(x => x.BeginTransactionAsync(IsolationLevel.Serializable, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            UnitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
            UnitOfWork.Setup(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            UnitOfWork.Setup(x => x.RollbackTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            Service = new OrganizationInvitationAcceptanceService(
                Invitations.Object,
                Memberships.Object,
                Roles.Object,
                Organizations.Object,
                Users.Object,
                CurrentUser.Object,
                UnitOfWork.Object,
                EmailConfirmation.Object);
        }

        public readonly string Token;
        public Organization Organization { get; }
        public OrganizationRole Role { get; }
        public OrganizationInvitation Invitation { get; }
        public List<OrganizationMember> AddedMemberships { get; } = [];
        public Mock<IBaseRepository<OrganizationInvitation>> Invitations { get; } = new();
        public Mock<IBaseRepository<OrganizationMember>> Memberships { get; } = new();
        public Mock<IBaseRepository<OrganizationRole>> Roles { get; } = new();
        public Mock<IBaseRepository<Organization>> Organizations { get; } = new();
        public Mock<UserManager<ApplicationUser>> Users { get; } = CreateUserManager();
        public Mock<ICurrentUserContext> CurrentUser { get; } = new();
        public Mock<IUnitOfWork> UnitOfWork { get; } = new();
        public Mock<IEmailConfirmationService> EmailConfirmation { get; } = new();
        public OrganizationInvitationAcceptanceService Service { get; }
    }

    private static OrganizationRole CreateActiveRole() => CreateRole(isActive: true);

    private static OrganizationRole CreateRole(bool isActive)
    {
        var role = (OrganizationRole)Activator.CreateInstance(typeof(OrganizationRole), nonPublic: true)!;
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.IsActive))!.SetValue(role, isActive);
        return role;
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager() => new(
        new Mock<IUserStore<ApplicationUser>>().Object,
        Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        Array.Empty<IUserValidator<ApplicationUser>>(),
        Array.Empty<IPasswordValidator<ApplicationUser>>(),
        new UpperInvariantLookupNormalizer(),
        new IdentityErrorDescriber(),
        null!,
        Mock.Of<Microsoft.Extensions.Logging.ILogger<UserManager<ApplicationUser>>>());
}
