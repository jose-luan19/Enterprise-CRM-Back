using System.Text;
using Enterprise_CRM_Back.Configurations.JwtSettings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Enterprise_CRM_Back.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(
       this IServiceCollection services,
       IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(JwtSettings.SectionName)
            .Get<JwtSettings>()
            ?? throw new InvalidOperationException("JWT configuration is missing.");

        if (string.IsNullOrWhiteSpace(settings.Issuer))
            throw new InvalidOperationException("JWT Issuer is required.");

        if (string.IsNullOrWhiteSpace(settings.Audience))
            throw new InvalidOperationException("JWT Audience is required.");

        if (string.IsNullOrWhiteSpace(settings.SigningKey))
            throw new InvalidOperationException("JWT SigningKey is required.");

        var signingKey = settings.SigningKey;

        var keyBytes = new byte[Encoding.UTF8.GetByteCount(signingKey)];

        if (!Convert.TryFromBase64String(signingKey, keyBytes, out var bytesWritten))
        {
            throw new InvalidOperationException(
                "JWT SigningKey must be a valid Base64 value.");
        }

        if (keyBytes.Length < 32)
            throw new InvalidOperationException(
                "JWT SigningKey must contain at least 32 bytes.");

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme =
                JwtBearerDefaults.AuthenticationScheme;

            options.DefaultChallengeScheme =
                JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.SaveToken = false;
            options.MapInboundClaims = false;

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(keyBytes),

                ValidateIssuer = true,
                ValidIssuer = settings.Issuer,

                ValidateAudience = true,
                ValidAudience = settings.Audience,

                ValidateLifetime = true,
                RequireExpirationTime = true,

                ClockSkew = TimeSpan.FromSeconds(30),

                NameClaimType = "name",
                RoleClaimType = "role"
            };
        });

        return services;
    }
}
