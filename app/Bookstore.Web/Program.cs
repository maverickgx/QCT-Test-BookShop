
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Data.Entity.SqlServer;
using System.Data.Entity;

namespace Bookstore.Web
{
    public class AppSettings
    {
        public string Environment { get; set; }
        public ServiceSettings Services { get; set; }
        public AuthenticationSettings Authentication { get; set; }
        public FileSettings Files { get; set; }
    }

    public class ServiceSettings
    {
        public string Authentication { get; set; }
        public string Database { get; set; }
        public string FileService { get; set; }
        public string ImageValidationService { get; set; }
        public string LoggingService { get; set; }
    }

    public class AuthenticationSettings
    {
        public CognitoSettings Cognito { get; set; }
    }

    public class CognitoSettings
    {
        public string LocalClientId { get; set; }
        public string AppRunnerClientId { get; set; }
        public string MetadataAddress { get; set; }
        public string CognitoDomain { get; set; }
    }

    public class FileSettings
    {
        public string BucketName { get; set; }
        public string CloudFrontDomain { get; set; }
    }

    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add configuration from appsettings.json and environment variables
            builder.Configuration.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true)
                .AddEnvironmentVariables();

            // Add connection strings
            // Note: Entity Framework 6 doesn't use AddDbContext like EF Core does
            // Connection string will be configured in a DbContext implementation

            // Add services to the container
            builder.Services.AddControllersWithViews();
            builder.Services.AddRazorPages();

            // Add session services
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(20);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });

            // Configure client-side validation
            builder.Services.AddMvc().AddViewOptions(options =>
            {
                options.HtmlHelperOptions.ClientValidationEnabled = true;
            });

            // Add application settings from Web.config
            builder.Services.Configure<AppSettings>(options =>
            {
                options.Environment = builder.Configuration["Environment"] ?? "Development";
                options.Services = new ServiceSettings
                {
                    Authentication = builder.Configuration["Services/Authentication"] ?? "local",
                    Database = builder.Configuration["Services/Database"] ?? "local",
                    FileService = builder.Configuration["Services/FileService"] ?? "local",
                    ImageValidationService = builder.Configuration["Services/ImageValidationService"] ?? "local",
                    LoggingService = builder.Configuration["Services/LoggingService"] ?? "local"
                };
                options.Authentication = new AuthenticationSettings
                {
                    Cognito = new CognitoSettings
                    {
                        LocalClientId = builder.Configuration["Authentication/Cognito/LocalClientId"],
                        AppRunnerClientId = builder.Configuration["Authentication/Cognito/AppRunnerClientId"],
                        MetadataAddress = builder.Configuration["Authentication/Cognito/MetadataAddress"],
                        CognitoDomain = builder.Configuration["Authentication/Cognito/CognitoDomain"]
                    }
                };
                options.Files = new FileSettings
                {
                    BucketName = builder.Configuration["Files/BucketName"],
                    CloudFrontDomain = builder.Configuration["Files/CloudFrontDomain"]
                };
            });

            var app = builder.Build();

            // Configure the HTTP request pipeline
            if (app.Environment.IsDevelopment() || app.Configuration["Environment"] == "Development")
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            // Use session middleware
            app.UseSession();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                // Register all areas
                endpoints.MapControllerRoute(
                    name: "areas",
                    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

                // Default route
                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");

                endpoints.MapRazorPages();
            });

            // Global error logging
            app.Use(async (context, next) =>
            {
                try
                {
                    await next();
                }
                catch (Exception ex)
                {
                    var logger = context.RequestServices.GetService<ILogger<Program>>();
                    logger?.LogError(ex, "Unhandled exception");
                    throw;
                }
            });

            app.Run();
        }
    }
}
