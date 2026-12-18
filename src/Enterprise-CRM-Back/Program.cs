using Application.IoC;
using Enterprise_CRM_Back.ExceptionHandling;
using Infrastructure.Auditing;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Seeding;
using Infrastructure.IoC;

namespace Enterprise_CRM_Back
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddControllers();
            builder.Services.AddExceptionHandler<BusinessConflictExceptionHandler>();
            builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();
            builder.Services.AddProblemDetails();
            builder.Services.AddApplication();
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();
            builder.Services.AddInfrastructure(builder.Configuration);

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
                app.UseSwaggerUI(options =>
                {
                    options.SwaggerEndpoint("/openapi/v1.json", "Enterprise CRM API v1");
                });
            }

            app.UseExceptionHandler();
            app.UseRouting();
            app.UseAuthentication();
            app.UseMiddleware<RequestAuditMiddleware>();
            app.UseHttpsRedirection();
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
