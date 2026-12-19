using Application.IoC;
using Enterprise_CRM_Back.ExceptionHandling;
using Enterprise_CRM_Back.Extensions;
using Infrastructure.Auditing;
using Infrastructure.Identity.Seeding;
using Infrastructure.IoC;

namespace Enterprise_CRM_Back
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllers();
            builder.Services.AddExceptionHandler<BusinessConflictExceptionHandler>();
            builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddApplication();
            builder.Services.AddOpenApi();
            builder.Services.AddInfrastructure(builder.Configuration);
            builder.Services.AddJwtAuthentication(builder.Configuration);

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
                app.UseSwaggerUI(options =>
                {
                    options.SwaggerEndpoint("/openapi/v1.json", "Enterprise CRM API");
                });
            }

            app.UseExceptionHandler();
            app.UseRouting();
            app.UseHttpsRedirection();
            app.UseAuthentication();
            app.UseMiddleware<RequestAuditMiddleware>();
            app.UseAuthorization();
            app.MapControllers();

            using (var scope = app.Services.CreateScope())
            {
                await PlatformRoleSeeder.SeedAsync(scope.ServiceProvider);
            }

            app.Run();
        }
    }
}
