using Application.IoC;
using Enterprise_CRM_Back.ExceptionHandling;
using Infrastructure.Auditing;
using Infrastructure.Identity.Seeding;
using Infrastructure.IoC;
using Microsoft.AspNetCore.DataProtection;

namespace Enterprise_CRM_Back;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllersWithViews();
        builder.Services.AddExceptionHandler<ValidationExceptionHandler>();
        builder.Services.AddExceptionHandler<BusinessConflictExceptionHandler>();
        builder.Services.AddExceptionHandler<IdentityOperationExceptionHandler>();
        builder.Services.AddExceptionHandler<EmailConfirmationExceptionHandler>();
        builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();
        builder.Services.AddProblemDetails();
        builder.Services.AddApplication();
        builder.Services.AddOpenApi();
        builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-EnterpriseCRM.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";
        });
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("Angular", policy =>
            {
                policy
                    .WithOrigins("https://localhost:4200")
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });
        builder.Services.AddDataProtection()
            .SetApplicationName("EnterpriseCRM")
            .PersistKeysToFileSystem(
                new DirectoryInfo("/app/data-protection-keys"));

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "Luan CRM API");
            });
        }

        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseRouting();
        app.UseCors("Angular");
        app.UseAuthentication();
        app.UseMiddleware<RequestAuditMiddleware>();
        app.UseAuthorization();
        app.MapControllers();

        using (var scope = app.Services.CreateScope())
        {
            await PlatformRoleSeeder.SeedAsync(scope.ServiceProvider);
            await OpenIddictApplicationSeeder.SeedAsync(
                scope.ServiceProvider,
                builder.Configuration,
                app.Environment);
        }

        await app.RunAsync();
    }
}
