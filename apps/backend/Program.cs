using System.Text;
using System.Threading.RateLimiting;
using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8106");

// ---- MVC + envelope-shaped model validation errors ----
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = ctx =>
    {
        var details = ctx.ModelState
            .Where(kvp => kvp.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid value." : e.ErrorMessage).ToArray());
        return new ObjectResult(new ApiResponseEnvelope<object>(false, null,
            new ApiError("VALIDATION_ERROR", "One or more validation errors occurred.", details),
            EnvelopeMetaFactory.Create(ctx.HttpContext))) { StatusCode = 400 };
    };
});

// ---- EF Core / SQLite ----
builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Library")
        ?? "Data Source=library.db;Cache=Shared"));

// ---- Repositories & Services ----
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<IAuthorRepository, AuthorRepository>();
builder.Services.AddScoped<IReadingListRepository, ReadingListRepository>();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();
builder.Services.AddScoped<IBookService, BookService>();
builder.Services.AddScoped<IReadingListService, ReadingListService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddHttpContextAccessor();

// ---- CORS: dev origin only ----
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins("http://localhost:5106")
    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
    .WithHeaders("Authorization", "Content-Type")
    .AllowCredentials()));

// ---- JWT ----
// Fail-closed: the committed development signing key must never sign tokens
// outside Development — it is public knowledge and would allow token forgery.
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is not configured (set Jwt__Key)");
if (!builder.Environment.IsDevelopment() &&
    string.Equals(jwtKey, "dev-only-digital-book-library-signing-key-0123456789abcdef", StringComparison.Ordinal))
    throw new InvalidOperationException("Jwt:Key is the committed development key; set Jwt__Key to a production secret");
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes");
// SEC-06: the refresh cookie is Secure by default; an explicit `false` is only
// accepted in the Development environment (a local http stack).
TokenService.AssertRefreshCookiePolicy(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateIssuer = true,
            ValidIssuer = "digital-book-library",
            ValidateAudience = true,
            ValidAudience = "digital-book-library-web",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        // SEC-05: access and refresh tokens share key/issuer/audience, so the
        // bearer handler would otherwise accept a 7-day refresh token (which
        // carries the Role claim) anywhere an access token is expected.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = ctx =>
            {
                var tokenType = ctx.Principal?.FindFirst(TokenService.TokenTypeClaim)?.Value;
                if (string.Equals(tokenType, TokenService.RefreshTokenType, StringComparison.Ordinal))
                {
                    ctx.Fail("Refresh tokens are not accepted as access tokens.");
                }
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

// ---- Rate limiting: sliding 100/min reads, fixed 10/min auth, 5/min review writes ----
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Items["RateLimited"] = true;
        await Task.CompletedTask;
    };
    options.AddPolicy("reads", ctx => RateLimitPartition.GetSlidingWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new SlidingWindowRateLimiterOptions { PermitLimit = 100, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6 }));
    options.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    // Per-user partition: see RateLimitKeys.ForUser (claims, then client IP).
    options.AddPolicy("review-writes", ctx => RateLimitPartition.GetFixedWindowLimiter(
        RateLimitKeys.ForUser(ctx.User, ctx.Connection.RemoteIpAddress?.ToString()),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

// ---- Swagger ----
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Digital Book Library API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization", Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        In = ParameterLocation.Header, Description = "Paste the accessToken from /api/auth/login."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() }
    });
    options.OperationFilter<EnvelopeOperationFilter>();
});

var app = builder.Build();

// ---- DB init + seed ----
// Seeded accounts use documented demo credentials, so seeding happens only in
// Development. SEED_DEMO=true outside Development is refused at startup (see
// DemoSeeding) rather than creating a known-password account in a deployment.
var seedDemo = DemoSeeding.Resolve(
    builder.Environment.IsDevelopment(),
    Environment.GetEnvironmentVariable(DemoSeeding.EnvironmentVariable));
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
    DbInitializer.Initialize(db, seedDemo);
}

app.UseMiddleware<RequestLoggingMiddleware>();
app.UseCors("Frontend");
app.UseAuthentication();
// After authentication: the "review-writes" policy partitions on the
// authenticated user, and ctx.User is anonymous until UseAuthentication has
// run. Endpoint policies ([EnableRateLimiting]) resolve from the routing
// metadata, which is available here.
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

// Swagger UI at /swagger
app.UseSwagger();
app.UseSwaggerUI();

// Enveloped health endpoint
app.MapGet("/api/health", (HttpContext ctx) =>
    Results.Json(new ApiResponseEnvelope<object>(true, new { status = "ok", service = "digital-book-library-api", time = DateTime.UtcNow }, null, EnvelopeMetaFactory.Create(ctx))));

// 429 responses shaped as the envelope
app.MapFallback(async ctx =>
{
    if (ctx.Items.ContainsKey("RateLimited"))
    {
        ctx.Response.StatusCode = 429;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(
            new ApiResponseEnvelope<object>(false, null, new ApiError("RATE_LIMITED", "Too many requests. Please slow down."),
                EnvelopeMetaFactory.Create(ctx))));
        return;
    }
    ctx.Response.StatusCode = 404;
    ctx.Response.ContentType = "application/json";
    await ctx.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(
        new ApiResponseEnvelope<object>(false, null, new ApiError("NOT_FOUND", "No such endpoint."),
            EnvelopeMetaFactory.Create(ctx))));
});

app.Run();
