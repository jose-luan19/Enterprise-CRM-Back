using System.Linq.Expressions;
using Application.Exceptions;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Services.Authentication.Registration;
using Moq;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.Registration;

public sealed class RegistrationCompletionServiceTests
{
    [Fact]
    public async Task CompleteAsync_RejectsUserWhoAlreadyOwnsAnOrganization()
    {
        var organizations = new Mock<IBaseRepository<Organization>>();
        var members = new Mock<IBaseRepository<OrganizationMember>>();
        members.Setup(x => x.ExistsAsync(It.IsAny<Expression<Func<OrganizationMember, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var service = new RegistrationCompletionService(organizations.Object, members.Object);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() =>
            service.CompleteAsync(Guid.NewGuid(), "Northwind", "DOC-1", TestContext.Current.CancellationToken));

        Assert.Equal("organization_already_owned", exception.Code);
        organizations.Verify(x => x.ExistsAsync(It.IsAny<Expression<Func<Organization, bool>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteAsync_RejectsDuplicateOrganizationDocument()
    {
        var organizations = new Mock<IBaseRepository<Organization>>();
        organizations.Setup(x => x.ExistsAsync(It.IsAny<Expression<Func<Organization, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var members = new Mock<IBaseRepository<OrganizationMember>>();
        members.Setup(x => x.ExistsAsync(It.IsAny<Expression<Func<OrganizationMember, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var service = new RegistrationCompletionService(organizations.Object, members.Object);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() =>
            service.CompleteAsync(Guid.NewGuid(), "Northwind", " DOC-1 ", TestContext.Current.CancellationToken));

        Assert.Equal("organization_document_already_exists", exception.Code);
        organizations.Verify(x => x.AddAsync(It.IsAny<Organization>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteAsync_CreatesOrganizationAndOwnerMembership()
    {
        var userId = Guid.NewGuid();
        Organization? createdOrganization = null;
        OrganizationMember? createdMembership = null;
        var organizations = new Mock<IBaseRepository<Organization>>();
        organizations.Setup(x => x.ExistsAsync(It.IsAny<Expression<Func<Organization, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        organizations.Setup(x => x.AddAsync(It.IsAny<Organization>(), It.IsAny<CancellationToken>()))
            .Callback<Organization, CancellationToken>((entity, _) => createdOrganization = entity)
            .Returns(System.Threading.Tasks.Task.CompletedTask);
        var members = new Mock<IBaseRepository<OrganizationMember>>();
        members.Setup(x => x.ExistsAsync(It.IsAny<Expression<Func<OrganizationMember, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        members.Setup(x => x.AddAsync(It.IsAny<OrganizationMember>(), It.IsAny<CancellationToken>()))
            .Callback<OrganizationMember, CancellationToken>((entity, _) => createdMembership = entity)
            .Returns(System.Threading.Tasks.Task.CompletedTask);
        var service = new RegistrationCompletionService(organizations.Object, members.Object);

        await service.CompleteAsync(userId, "  Northwind  ", " DOC-1 ", TestContext.Current.CancellationToken);

        Assert.NotNull(createdOrganization);
        Assert.Equal("Northwind", createdOrganization.Name);
        Assert.Equal("DOC-1", createdOrganization.Document);
        Assert.NotNull(createdMembership);
        Assert.Equal(createdOrganization.Id, createdMembership.OrganizationId);
        Assert.Equal(userId, createdMembership.UserId);
        Assert.Equal(OrganizationRoleTypeEnum.Owner, createdMembership.OrganizationRoleId);
        organizations.Verify(x => x.AddAsync(It.IsAny<Organization>(), TestContext.Current.CancellationToken), Times.Once);
        members.Verify(x => x.AddAsync(It.IsAny<OrganizationMember>(), TestContext.Current.CancellationToken), Times.Once);
    }
}
