using System.Text.Json.Serialization;
using HomeTour.Api.Auth;
using HomeTour.Api.Common;
using HomeTour.Api.Filters;
using HomeTour.Api.Middleware;
using HomeTour.Application;
using HomeTour.Application.Abstractions;
using HomeTour.Application.Common;
using Microsoft.AspNetCore.Mvc;
using HomeTour.Infrastructure;
using HomeTour.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Serilog;

// Bootstrap logger so startup errors are written to the console too.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    builder.Services.AddControllers(o =>
        {
            o.ModelBinderProviders.Insert(0, new HomeTour.Api.Binding.PagedQueryModelBinderProvider());
            o.Filters.Add<FluentValidationFilter>();
            o.Filters.Add<EnvelopeResultFilter>();
        })
        .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
        .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
        {
            // Model binding errors use the envelope (1001) instead of the default ProblemDetails 400.
            var errors = ctx.ModelState
                .Where(e => e.Value is { Errors.Count: > 0 })
                .ToDictionary(
                    e => string.Join('.', e.Key.TrimStart('$', '.').Split('.')
                        .Select(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName)),
                    e => e.Value!.Errors
                        .Select(x => string.IsNullOrEmpty(x.ErrorMessage) ? "Dữ liệu không hợp lệ" : x.ErrorMessage)
                        .ToArray());
            return new ObjectResult(ApiResponse.Fail(ErrorCodes.ValidationError, "Dữ liệu không hợp lệ", errors))
            {
                StatusCode = StatusCodes.Status400BadRequest,
            };
        });
    builder.Services.AddApplication();
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
    builder.Services.AddInfrastructure(builder.Configuration);
    var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
    if (string.IsNullOrWhiteSpace(jwt.Secret) || jwt.Secret.Length < 32)
    {
        throw new InvalidOperationException(
            "Jwt:Secret is missing or shorter than 32 characters. Set it via user-secrets or environment variable Jwt__Secret.");
    }
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(o =>
        {
            // Keep claim names as issued ("sub", "username") instead of mapping to legacy URIs.
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = jwt.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwt.Secret)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
            };
        });
    // Every endpoint requires auth unless marked [AllowAnonymous].
    builder.Services.AddAuthorization(o =>
        o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    var app = builder.Build();

    if (app.Environment.IsDevelopment())
    {
        await app.MigrateAndSeedAsync();
    }

    app.UseSerilogRequestLogging();
    app.UseMiddleware<ExceptionMiddleware>();
    app.UseMiddleware<StatusCodeEnvelopeMiddleware>();

    app.UseSwagger();
    app.UseSwaggerUI();

    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

// Exposed for WebApplicationFactory-based tests, if ever needed.
public partial class Program { }
