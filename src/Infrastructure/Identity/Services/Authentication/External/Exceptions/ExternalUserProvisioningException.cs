using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication.External.Exceptions;

public sealed class ExternalUserProvisioningException : Exception
{
    public string ErrorCode { get; }

    public IEnumerable<IdentityError> IdentityErrors { get; }

    public ExternalUserProvisioningException(
        string errorCode,
        IEnumerable<IdentityError> identityErrors)
        : base(errorCode)
    {
        ErrorCode = errorCode;
        IdentityErrors = identityErrors.ToArray();
    }
}
