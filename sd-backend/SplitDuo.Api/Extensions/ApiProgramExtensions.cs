using System.Text.Json;
using System.Threading.RateLimiting;
using HealthChecks.NpgSql;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Npgsql;
using Scalar.AspNetCore;
using Serilog;
using System.ClientModel;
using OpenAI.Chat;
using SplitDuo.Api.Features.Ai.Filters;
using SplitDuo.Api.Features.Ai.Services;
using SplitDuo.Api.Features.Authentication.Filters;
using SplitDuo.Api.Features.Authentication.Services;
using SplitDuo.Api.Features.Receipts.Services;
using SplitDuo.Api.Features.Common.Services;
using SplitDuo.Api.Features.Expenses.Services;
using SplitDuo.Api.Features.RecurringExpenses.Services;
using SplitDuo.Api.Features.Settlements.Services;
using SplitDuo.Api.Features.ExpenseAttachments.Services;
using SplitDuo.Api.Features.UserAvatars.Services;
using SplitDuo.Api.Features.Aliases.Services;
using SplitDuo.Api.Features.Groups.Services;
using SplitDuo.Api.Features.Invitations.Services;
using SplitDuo.Api.Features.System.Services;
using SplitDuo.Core.Domain.Enums;
using SplitDuo.Api.Features.Users.Services;
using SplitDuo.Api.Health;
using SplitDuo.Core.Extensions;
using SplitDuo.Core.Factories;
using SplitDuo.Core.Options;
using SplitDuo.Core.Services.Exports;
using SplitDuo.Core.Services.Imports;

namespace SplitDuo.Api.Extensions;

public static class ApiProgramExtensions
{
    public static void AddServices(this WebApplicationBuilder builder)
    {
        builder.AddInfrastructure();
        builder.Services.AddControllers();
        builder.Services.AddOpenApi(options =>
            options.AddDocumentTransformer((document, _, _) =>
            {
                // Keep info.version in the generated OpenAPI spec in sync with the release version
                document.Info.Version = typeof(ApiProgramExtensions).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
                return Task.CompletedTask;
            }));

        // Register API layer services
        builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
        builder.Services.AddSingleton<UnknownUserPasswordHash>();
        builder.Services.AddScoped<ITokenGenerator, TokenGenerator>();
        builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
        builder.Services.AddScoped<ITwoFactorService, TwoFactorService>();
        builder.Services.AddScoped<IUserContextService, UserContextService>();
        builder.Services.AddScoped<IUsersService, UsersService>();
        builder.Services.AddScoped<IEmailChangeService, EmailChangeService>();
        builder.Services.AddScoped<IGroupsService, GroupsService>();
        builder.Services.AddScoped<IAliasesService, AliasesService>();
        builder.Services.AddScoped<IInvitationsService, InvitationsService>();
        builder.Services.AddScoped<IExpensesService, ExpensesService>();
        builder.Services.AddScoped<IRecurringExpensesService, RecurringExpensesService>();
        builder.Services.AddScoped<ISettlementsService, SettlementsService>();
        builder.Services.AddScoped<IExpenseAttachmentsService, ExpenseAttachmentsService>();
        builder.Services.AddScoped<IUserAvatarsService, UserAvatarsService>();
        builder.Services.AddScoped<IBalancesService, BalancesService>();
        builder.Services.AddScoped<IExportsService, SplitDuoExportsService>();
        builder.Services.AddScoped<IImportValidatorService, ImportValidatorServiceService>();

        // Admin system notifications
        builder.Services.AddSingleton<ICurrentVersionProvider, AssemblyCurrentVersionProvider>();
        builder.Services.AddSingleton<UpdateCheckState>();
        builder.Services.AddSingleton<UpdateNotificationProvider>();
        builder.Services.AddSingleton<INotificationProvider>(sp => sp.GetRequiredService<UpdateNotificationProvider>());
        // Named client registers IHttpClientFactory; plain singleton for the service itself
        // (must not be scoped: consumed by the singleton UpdateCheckBackgroundService).
        builder.Services.AddHttpClient("VersionFeed",
            client => client.Timeout = TimeSpan.FromSeconds(10));
        builder.Services.AddSingleton<IVersionFeedService, VersionFeedService>();
        builder.Services.AddHostedService<UpdateCheckBackgroundService>();

        // Register keyed services
        builder.Services.AddKeyedScoped<IImportsService, CospendImportsService>(ImportType.Cospend);
        builder.Services.AddKeyedScoped<IImportsService, SplitDuoImportsService>(ImportType.SplitDuo);
        builder.Services.AddKeyedScoped<IImportsService, SplitwiseImportsService>(ImportType.Splitwise);
        builder.Services.AddKeyedScoped<IImportsService, SplitDuoAliasImportsService>(ImportType.SplitDuoAlias);

        // Register factories
        builder.Services.AddScoped<IImportServiceFactory, ImportServiceFactory>();

        // AI / receipt parsing
        builder.Services.AddScoped<RequiresAiFilter>();
        builder.Services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<AiOptions>>().Value;
            if (!options.IsEnabled) return null!;
            var credential = new ApiKeyCredential(
                string.IsNullOrWhiteSpace(options.ApiKey) ? "no-key" : options.ApiKey);
            var clientOptions = new OpenAI.OpenAIClientOptions { Endpoint = new Uri(options.BaseUrl!) };
            return new ChatClient(options.Model!, credential, clientOptions);
        });
        builder.Services.AddScoped<IReceiptParserService, ReceiptParserService>();
        builder.Services.AddScoped<IAiCallLogger, AiCallLogger>();
        builder.Services.AddScoped<IAiUsageService, AiUsageService>();

        // DefaultHealthCheckService invokes registration.Factory on every evaluation with a
        // fresh scope. The cached check MUST be a process-wide singleton, or every request
        // gets its own empty cache and still opens a database connection (SEC-11).
        builder.Services.AddSingleton(sp =>
        {
            var dbOptions = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var connectionString = new NpgsqlConnectionStringBuilder(dbOptions.ConnectionString)
            {
                Timeout = 3
            }.ConnectionString;

            return new CachedHealthCheck(
                new NpgSqlHealthCheck(new NpgSqlHealthCheckOptions(connectionString)),
                sp.GetRequiredService<TimeProvider>(),
                TimeSpan.FromSeconds(10));
        });

        builder.Services.AddHealthChecks()
            .Add(new HealthCheckRegistration(
                "database",
                sp => sp.GetRequiredService<CachedHealthCheck>(),
                failureStatus: HealthStatus.Unhealthy,
                tags: ["db", "postgresql"],
                timeout: TimeSpan.FromSeconds(5)));

        builder.Services.AddSplitDuoForwardedHeaders();
        builder.Services.AddRateLimiter(opts => opts.AddRateLimitingPolicies());
        builder.Services.AddSingleton(_ => AccountRateLimiter.Create());
        builder.Services.AddSingleton<AccountRateLimitFilter>();
    }

    public static void ConfigureServices(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
            app.UseCors(builder => builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader().WithExposedHeaders("Content-Disposition"));
        }

        // No app-level HTTPS redirect: TLS is terminated by the reverse proxy in front of
        // the container, and this process only ever listens on plain HTTP. The middleware
        // therefore has no port to redirect to (logging "Failed to determine the https
        // port for redirect" on the first request), and would redirect-loop if one were
        // ever inferred from a proxy. The proxy owns the HTTP->HTTPS redirect.
        app.UseSerilogRequestLogging();

        // Serve static files from wwwroot (.webmanifest needs explicit MIME type)
        var contentTypeProvider = new FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".webmanifest"] = "application/manifest+json";

        // The service worker, manifest, and SPA shell must never be held stale by the browser —
        // every other static asset keeps its default caching.
        static void SetNoCacheForAppShell(StaticFileResponseContext context)
        {
            var fileName = Path.GetFileName(context.File.Name);
            if (fileName.Equals("sw.js", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("manifest.webmanifest", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("index.html", StringComparison.OrdinalIgnoreCase))
            {
                context.Context.Response.Headers.CacheControl = "no-cache";
            }
        }

        var noCacheStaticFileOptions = new StaticFileOptions
        {
            ContentTypeProvider = contentTypeProvider,
            OnPrepareResponse = SetNoCacheForAppShell,
        };
        app.UseStaticFiles(noCacheStaticFileOptions);

        var databaseOnly = new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("db"),
            ResponseWriter = HealthResponseWriter.WriteStatusOnly
        };

        app.MapHealthChecks("/health", databaseOnly)
            .RequireRateLimiting(AuthRateLimiting.HealthPolicyName);

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthResponseWriter.WriteStatusOnly
        });

        app.MapHealthChecks("/health/details", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("db"),
            ResponseWriter = HealthResponseWriter.WriteDetailed
        })
            .RequireRateLimiting(AuthRateLimiting.HealthPolicyName)
            .RequireAuthorization("SystemAdmin");

        app.UseRequestLocalization();
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();

        // Fallback to serve the SPA for client-side routing (same no-cache rule as static files)
        app.MapFallbackToFile("index.html", noCacheStaticFileOptions);
    }

    /// <summary>
    /// One line at startup so an operator can tell "push turned off" from "push
    /// misconfigured" without waiting for the first notification to fail. Never logs key
    /// material — only whether the pair is usable and which variable to look at.
    /// </summary>
    public static void LogPushConfiguration(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<PushOptions>>().Value;
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("SplitDuo.Push");

        if (options.IsConfigured)
        {
            logger.LogInformation("Web push enabled (VAPID subject: {Subject})", options.Subject);
            return;
        }

        if (!options.HasAnyKey)
        {
            logger.LogInformation(
                "Web push disabled — set SD_VAPID_PUBLIC_KEY and SD_VAPID_PRIVATE_KEY to enable notifications");
            return;
        }

        logger.LogWarning(
            "Web push misconfigured — SD_VAPID_PUBLIC_KEY/SD_VAPID_PRIVATE_KEY are set but unusable. " +
            "The public key must be a 65-byte base64url P-256 point; generate a pair with " +
            "'npx web-push generate-vapid-keys'. Push stays disabled.");
    }
}