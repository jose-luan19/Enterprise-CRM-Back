using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Domain.Entities;

public sealed class CustomerTests
{
    [Fact]
    public void SoftDelete_CapturesAndRestore_ClearsAuditData()
    {
        var customer = new Customer(
            Guid.NewGuid(), "Acme", "123", "acme@test.com", "555",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);
        var deletedByUserId = Guid.NewGuid();

        customer.SoftDelete(deletedByUserId);

        Assert.True(customer.IsDeleted);
        Assert.Equal(DateTimeKind.Utc, customer.DeletedAt!.Value.Kind);
        Assert.Equal(deletedByUserId, customer.DeletedByUserId);

        customer.Restore();

        Assert.False(customer.IsDeleted);
        Assert.Null(customer.DeletedAt);
        Assert.Null(customer.DeletedByUserId);
    }
}
