using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using BarManagement.Api.Commands;
using BarManagement.Api.HealthChecks;
using BarManagement.Api.Security;
using BarManagement.Application.Demo;
using BarManagement.Application.Finance;
using BarManagement.Application.Orders;
using BarManagement.Application.Products;
using BarManagement.Application.Reports;
using BarManagement.Application.WorkHours;
using BarManagement.Infrastructure;
using BarManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var jwtSettings = new JwtSettings
{
    SigningKey = builder.Configuration["Authentication:Jwt:SigningKey"] ?? string.Empty,
    Issuer = builder.Configuration["Authentication:Jwt:Issuer"] ?? "BarManagement.Api",
    Audience = builder.Configuration["Authentication:Jwt:Audience"] ?? "BarManagement.Client",
    ExpirationMinutes = builder.Configuration.GetValue<int?>(
        "Authentication:Jwt:ExpirationMinutes") ?? 60
};
if (Encoding.UTF8.GetByteCount(jwtSettings.SigningKey) < 32)
{
    throw new InvalidOperationException(
        "Configure Authentication:Jwt:SigningKey with at least 32 UTF-8 bytes " +
        "using User Secrets in development or a secret environment variable.");
}

if (jwtSettings.ExpirationMinutes is < 1 or > 1440)
{
    throw new InvalidOperationException(
        "Authentication:Jwt:ExpirationMinutes must be between 1 and 1440.");
}

var knownProxies = builder.Configuration.GetSection("Security:KnownProxies").Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in knownProxies)
    {
        if (IPAddress.TryParse(proxy, out var ipAddress))
        {
            options.KnownProxies.Add(ipAddress);
        }
    }
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod());
    });
}

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 2 * 1024 * 1024;
});
builder.Services.AddRequestTimeouts(options =>
{
    options.DefaultPolicy =
        new Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutPolicy
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
});

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(allowIntegerValues: false));
    });
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessHealthCheck>("database");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddScoped<IDemoGreetingService, DemoGreetingService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IDailyMenuService, DailyMenuService>();
builder.Services.AddScoped<IFinanceService, FinanceService>();
builder.Services.AddScoped<IFinanceReportService, FinanceReportService>();
builder.Services.AddScoped<IWorkHoursService, WorkHoursService>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<BarManagementDbContext>()
    .AddDefaultTokenProviders()
    .AddSignInManager();
builder.Services.Configure<JwtSettings>(options =>
{
    options.SigningKey = jwtSettings.SigningKey;
    options.Issuer = jwtSettings.Issuer;
    options.Audience = jwtSettings.Audience;
    options.ExpirationMinutes = jwtSettings.ExpirationMinutes;
});
builder.Services.AddSingleton<JwtTokenService>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
            NameClaimType = "name",
            RoleClaimType = "role"
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var subject = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                var tokenStamp = principal?.FindFirst(JwtTokenService.SecurityStampClaimType)?.Value;
                if (!Guid.TryParse(subject, out var userId) ||
                    string.IsNullOrWhiteSpace(tokenStamp))
                {
                    context.Fail("Invalid token claims.");
                    return;
                }

                var userManager = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(userId.ToString());
                if (user is null ||
                    await userManager.IsLockedOutAsync(user) ||
                    string.IsNullOrWhiteSpace(user.SecurityStamp) ||
                    !CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(tokenStamp),
                        Encoding.UTF8.GetBytes(user.SecurityStamp)))
                {
                    context.Fail("Account is inactive or token has been invalidated.");
                }
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

if (args.Length > 0 && args[0] == "create-admin")
{
    if (args.Length != 1)
    {
        throw new ArgumentException("Usage: dotnet run -- create-admin");
    }

    await InitialAdminCommand.RunAsync(app.Services);
    return;
}

var devDatabaseMigrated = false;
var devMigrationLock = new SemaphoreSlim(1, 1);
var lastDevMigrationAttemptUtc = DateTimeOffset.MinValue;

if (app.Environment.IsDevelopment())
{
    using var startupScope = app.Services.CreateScope();
    var startupDb = startupScope.ServiceProvider.GetRequiredService<BarManagementDbContext>();
    var startupLogger = startupScope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("DatabaseStartup");

    if (startupDb.Database.IsRelational() &&
        startupDb.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
    {
        lastDevMigrationAttemptUtc = DateTimeOffset.UtcNow;
        try
        {
            using var startupCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await startupDb.Database.MigrateAsync(startupCts.Token);
            devDatabaseMigrated = true;
        }
        catch (Exception ex)
        {
            startupLogger.LogWarning(
                ex,
                "PostgreSQL indisponível na inicialização ou falha ao aplicar migrations de desenvolvimento. " +
                "Verifique se o serviço do PostgreSQL (ex.: postgresql-x64-18) está iniciado.");
        }
    }
    else
    {
        devDatabaseMigrated = true;
    }
}

app.UseForwardedHeaders();

var requireHttps = builder.Configuration.GetValue<bool?>("Security:RequireHttps")
    ?? app.Environment.IsProduction();
if (requireHttps)
{
    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseRequestTimeouts();
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
        var error = exceptionFeature?.Error;
        if (error is not null)
        {
            var logger = context.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("GlobalExceptionHandler");
            logger.LogError(
                error,
                "Unhandled exception on {Method} {Path}",
                context.Request.Method,
                context.Request.Path.Value);
        }

        if (error is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge })
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status413PayloadTooLarge,
                Title = "Arquivo muito grande",
                Detail = "A imagem enviada excede o limite maximo de 2 MB.",
                Extensions =
                {
                    ["traceId"] = context.TraceIdentifier
                }
            });
            return;
        }

        if (IsDatabaseConnectionFailure(error))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Banco de dados indisponível",
                Detail = "Não foi possível conectar ao PostgreSQL. Verifique se o serviço do banco de dados está iniciado.",
                Extensions =
                {
                    ["traceId"] = context.TraceIdentifier
                }
            });
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Erro interno",
            Detail = "Nao foi possivel processar a requisicao.",
            Extensions =
            {
                ["traceId"] = context.TraceIdentifier
            }
        });
    });
});

app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId) ||
        !CorrelationIdPattern().IsMatch(correlationId))
    {
        correlationId = context.TraceIdentifier;
    }

    context.Response.Headers["X-Correlation-Id"] = correlationId;
    context.Items["CorrelationId"] = correlationId;
    var logger = context.RequestServices
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("HttpRequest");
    using (logger.BeginScope(new Dictionary<string, object?>
    {
        ["CorrelationId"] = correlationId
    }))
    {
        await next();
        logger.LogInformation(
            "HTTP {Method} {Path} responded {StatusCode}",
            context.Request.Method,
            context.Request.Path.Value,
            context.Response.StatusCode);
    }
});

if (allowedOrigins.Length > 0)
{
    app.UseCors();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var uploadsRoot = Path.Combine(builder.Environment.ContentRootPath, "uploads");
Directory.CreateDirectory(Path.Combine(uploadsRoot, "products"));
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Context.Response.Headers["Cache-Control"] = "public,max-age=86400";
    }
});

if (app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        if (!devDatabaseMigrated &&
            context.Request.Path.StartsWithSegments("/api/auth") &&
            DateTimeOffset.UtcNow - lastDevMigrationAttemptUtc > TimeSpan.FromSeconds(5))
        {
            await devMigrationLock.WaitAsync(context.RequestAborted);
            try
            {
                if (!devDatabaseMigrated &&
                    DateTimeOffset.UtcNow - lastDevMigrationAttemptUtc > TimeSpan.FromSeconds(5))
                {
                    lastDevMigrationAttemptUtc = DateTimeOffset.UtcNow;
                    var db = context.RequestServices.GetRequiredService<BarManagementDbContext>();
                    if (db.Database.IsRelational() &&
                        db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        try
                        {
                            using var migrateCts = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
                            migrateCts.CancelAfter(TimeSpan.FromSeconds(4));
                            await db.Database.MigrateAsync(migrateCts.Token);
                            devDatabaseMigrated = true;
                        }
                        catch
                        {
                            // Deixa a requisição seguir para que o handler retorne 503 se o banco seguir offline.
                        }
                    }
                    else
                    {
                        devDatabaseMigrated = true;
                    }
                }
            }
            finally
            {
                devMigrationLock.Release();
            }
        }

        await next();
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false
    }).AllowAnonymous();
app.MapHealthChecks("/health/live",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false
    }).AllowAnonymous();
app.MapHealthChecks("/health/ready",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = check => check.Name == "database"
    }).AllowAnonymous();

app.Run();

public partial class Program
{
    [GeneratedRegex(@"^[a-zA-Z0-9\-_]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex CorrelationIdPattern();

    private static bool IsDatabaseConnectionFailure(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SocketException or TimeoutException)
            {
                return true;
            }
        }

        return false;
    }
}
