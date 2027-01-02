using System.Security.Claims;
using Ecommerce.Api.Infrastructure.Auth;
using Ecommerce.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using System.Threading.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ============================
// Services
// ============================


// الرفع الكبير (فيديو وصور) مسموح فقط بدوال الأدمن اللي عليها RequestSizeLimit، والباقي محدود.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 5L * 1024L * 1024L;
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 500L * 1024L * 1024L;
    options.ValueLengthLimit = int.MaxValue;
    options.MultipartHeadersLengthLimit = int.MaxValue;
});

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AdminScope>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton<Ecommerce.Api.Infrastructure.SkinCheck.SkinCheckQuota>();
builder.Services.AddSingleton<Ecommerce.Api.Infrastructure.SkinCheck.SkinCheckService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (ctx, ct) =>
        await ctx.HttpContext.Response.WriteAsJsonAsync(new { message = "طلبات كثيرة. انتظر دقيقة وحاول من جديد." }, ct);
    // العمليات المفتوحة بدون تسجيل دخول. الحد واسع لأن شبكات الموبايل تشارك نفس العنوان.
    options.AddPolicy("public-write", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ClientAddress.Of(ctx), _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddScoped<Ecommerce.Api.Infrastructure.Images.MediaOptimizationService>();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    // ✅ يمنع تعارض أسماء الـ Schemas
    c.CustomSchemaIds(t => t.FullName!.Replace("+", "."));

    // ✅ Swagger Authorize (JWT Bearer)
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "اكتب بهذا الشكل: Bearer {token}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ============================
// DbContext (Connection String Fix)
// ============================

static string NormalizeConn(string raw)
{
    raw = (raw ?? "").Trim();

    // إذا واحد مخزنها بالخطأ: psql 'postgresql://...'
    if (raw.StartsWith("psql", StringComparison.OrdinalIgnoreCase))
    {
        // remove leading "psql"
        raw = raw.Substring(4).Trim();
    }

    // remove wrapping quotes: '...' or "..."
    if ((raw.StartsWith("'") && raw.EndsWith("'")) || (raw.StartsWith("\"") && raw.EndsWith("\"")))
    {
        raw = raw.Substring(1, raw.Length - 2).Trim();
    }

    return raw;
}

var connRaw =
    builder.Configuration.GetConnectionString("Default")
    ?? builder.Configuration["ConnectionStrings__Default"]
    ?? builder.Configuration["ConnectionStrings:Default"]
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__Default")
    ?? Environment.GetEnvironmentVariable("ConnectionStrings:Default")
    ?? "";

var conn = NormalizeConn(connRaw);

if (string.IsNullOrWhiteSpace(conn))
    throw new Exception("Missing connection string: ConnectionStrings:Default");

// لو تريد تشوفها باللوغ (بدون كشفها كاملة) تقدر تطبع جزء:
Console.WriteLine($"DB Conn set (len={conn.Length})");

builder.Services.AddDbContext<AppDbContext>(opt =>
{
    opt.UseNpgsql(conn);
});

// Object storage (images)
builder.Services.Configure<Ecommerce.Api.Infrastructure.Storage.ObjectStorageOptions>(builder.Configuration.GetSection("ObjectStorage"));
builder.Services.PostConfigure<Ecommerce.Api.Infrastructure.Storage.ObjectStorageOptions>(opt =>
{
    // دعم أسماء بيئة أقدم: ObjectStorage__ServiceUrl
    if (string.IsNullOrWhiteSpace(opt.Endpoint) && !string.IsNullOrWhiteSpace(opt.ServiceUrl))
        opt.Endpoint = opt.ServiceUrl;

    // توحيد PublicBaseUrl + KeyPrefix:
    // إذا PublicBaseUrl يحتوي path مثل: https://pub-xxx.r2.dev/uploads
    // ولم يتم ضبط KeyPrefix -> نستخرجه تلقائياً ("uploads") ونحذف الـ path من PublicBaseUrl
    if (!string.IsNullOrWhiteSpace(opt.PublicBaseUrl))
    {
        try
        {
            var uri = new Uri(opt.PublicBaseUrl);
            var path = uri.AbsolutePath?.Trim('/');
            if (!string.IsNullOrWhiteSpace(path) && string.IsNullOrWhiteSpace(opt.KeyPrefix))
                opt.KeyPrefix = path;

            // احتفظ فقط بالـ origin (scheme + host + port)
            var origin = uri.GetLeftPart(UriPartial.Authority);
            opt.PublicBaseUrl = origin;
        }
        catch
        {
            // ignore invalid urls
        }
    }
});

builder.Services.AddSingleton<Ecommerce.Api.Infrastructure.Storage.IObjectStorage>(sp =>
{
    var opt = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Ecommerce.Api.Infrastructure.Storage.ObjectStorageOptions>>().Value;
    var provider = (opt.Provider ?? "Local").Trim().ToLowerInvariant();

    // ✅ Fail-safe: if S3 is selected but required config is missing, fall back to local storage
    // instead of crashing requests (common on Fly when env vars aren't set yet).
    if (provider == "s3")
    {
        var hasEndpointOrRegion = !string.IsNullOrWhiteSpace(opt.Endpoint) || !string.IsNullOrWhiteSpace(opt.ServiceUrl) || !string.IsNullOrWhiteSpace(opt.Region);
        var hasKeys = !string.IsNullOrWhiteSpace(opt.AccessKeyId) && !string.IsNullOrWhiteSpace(opt.SecretAccessKey);
        var hasBucket = !string.IsNullOrWhiteSpace(opt.Bucket);

        if (hasEndpointOrRegion && hasKeys && hasBucket)
            return new Ecommerce.Api.Infrastructure.Storage.S3ObjectStorage(
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Ecommerce.Api.Infrastructure.Storage.ObjectStorageOptions>>());

        provider = "local";
    }

    return new Ecommerce.Api.Infrastructure.Storage.LocalObjectStorage(
        sp.GetRequiredService<IWebHostEnvironment>(),
        sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Ecommerce.Api.Infrastructure.Storage.ObjectStorageOptions>>());
});

// ============================
// CORS
// ============================

builder.Services.AddCors(opt =>
{
    opt.AddPolicy("cors", p =>
    {
        p.AllowAnyHeader()
         .AllowAnyMethod()
         .AllowCredentials()
         .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var u)
             && (u.Host == "drseoulbeauty.store" || u.Host.EndsWith(".drseoulbeauty.store") || u.IsLoopback));
    });
});

// ============================
// JWT Auth
// ============================

var signingKey = JwtSigningKey.Resolve(config);
builder.Services.AddSingleton(signingKey);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey.Key,
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            // التوكن يبقى صالح 7 أيام، لذلك نرفضه إذا الحساب انحذف.
            OnTokenValidated = async ctx =>
            {
                var idStr = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                // ونرفضه أيضاً إذا تغيرت صلاحية الحساب بعد إصداره (مثلاً أدمن رجع زبون).
                var role = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
                var active = Guid.TryParse(idStr, out var id)
                    && await db.Users.AnyAsync(u => u.Id == id && u.PasswordHash != "" && u.Role == role, ctx.HttpContext.RequestAborted);
                if (!active) ctx.Fail("Account no longer exists.");
            }
        };
    });

builder.Services.AddAuthorization();

// ============================
// App
// ============================

var app = builder.Build();

// IMPORTANT: When running behind a reverse proxy (Fly/Cloudflare/Vercel/etc.) the app
// receives X-Forwarded-* headers. Without this middleware, Request.Scheme might be "http"
// which causes generated asset URLs to be invalid on an https site.
var fwd = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost
};
// Accept forwarded headers from any proxy in this environment.
fwd.KnownNetworks.Clear();
fwd.KnownProxies.Clear();
app.UseForwardedHeaders(fwd);

// ============================
// Global exception -> JSON (حتى ما يصير body فارغ مع 500)
// ============================
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json; charset=utf-8";

        // trace id يفيدك تربط الخطأ باللوغ على Fly
        var traceId = context.TraceIdentifier;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Internal Server Error",
            traceId
        });
    });
});

// Swagger للتطوير فقط، حتى ما تنكشف قائمة كل دوال الأدمن للعامة.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Use((context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    return next();
});

// HTTPS Redirect (اختياري - Fly عادة يضبطه)
app.UseHttpsRedirection();

// Serve /wwwroot if present
app.UseStaticFiles();

// Serve uploaded files from ContentRootPath/uploads at /uploads
// (e.g. /uploads/brands/{brandId}/logo.png)
var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "uploads");
Directory.CreateDirectory(uploadsPath);

// ✅ Return a placeholder image instead of 404 for missing uploads
// This prevents broken thumbnails on the UI when the physical file is missing
// (e.g. Fly volume reset, seed data without files, etc.).
// We still keep the real file serving via StaticFiles below.
var placeholderPng = Convert.FromBase64String(
    // 1x1 transparent PNG
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMB/6X2qzUAAAAASUVORK5CYII="
);

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads", out var remaining))
    {
        var rel = (remaining.Value ?? string.Empty).TrimStart('/');
        if (!string.IsNullOrWhiteSpace(rel))
        {
            // Normalize path separators to avoid path traversal
            rel = rel.Replace("..", string.Empty)
                     .Replace('\\', '/')
                     .TrimStart('/');

            var fullPath = Path.Combine(uploadsPath, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                context.Response.StatusCode = StatusCodes.Status200OK;
                context.Response.ContentType = "image/png";
                await context.Response.Body.WriteAsync(placeholderPng);
                return;
            }
        }
    }

    await next();
});

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx =>
    {
        // صور المنتجات بعد التحويل WebP تحمل أسماء فريدة، لذلك الكاش الطويل آمن ومفيد للأداء.
        ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
    }
});

app.UseRouting();

app.UseCors("cors");

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

// ============================
// ✅ Apply EF Migrations (Auto)
// ============================
// المشكلة اللي عندك (500 على /api/admin/products و DELETE brand) غالباً بسبب إن
// قاعدة البيانات على Fly ما مطبّقة آخر Migrations (مثلاً عمود Product.Brand).
// عشان ما تعتمد على إعدادات يدوية، نخلي التطبيق يطبّق المايغريشن تلقائياً
// إلا إذا حبيت توقفه بإضافة: SKIP_MIGRATIONS=true

try
{
    var skipRaw = (Environment.GetEnvironmentVariable("SKIP_MIGRATIONS") ?? "")
        .Trim()
        .ToLowerInvariant();

    var skipMigrations = skipRaw is "1" or "true" or "yes" or "y" or "on";

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (!skipMigrations)
    {
        try
        {
            Console.WriteLine("Applying EF migrations (auto)...");
            db.Database.Migrate();
            Console.WriteLine("EF migrations applied.");
        }
        catch (Exception migrateEx)
        {
            // لا توقف تشغيل التطبيق إذا فشل EF migration بسبب اختلاف قديم بقاعدة الإنتاج.
            // نكمل بعدها على DbBootstrapper لأنه يستخدم ADD COLUMN IF NOT EXISTS ويصلح السكيمة بأمان.
            Console.WriteLine("⚠️ EF migrations failed, continuing with DbBootstrapper: " + migrateEx.Message);
        }
    }
    else
    {
        Console.WriteLine("SKIP_MIGRATIONS enabled -> skipping EF migrations.");
    }

    // ✅ لازم يشتغل حتى لو فشل EF Migrate، لأن أخطاء التسجيل الحالية سببها أعمدة/جداول ناقصة.
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbBootstrapper");
    DbBootstrapper.EnsureCoreSchemaAsync(db, logger).GetAwaiter().GetResult();
}
catch (Exception ex)
{
    // لا نسقط التطبيق إذا فشل المايغريشن، حتى تقدر تشوف اللوج وتصلح DB لاحقاً.
    Console.WriteLine("❌ Failed to apply EF migrations/bootstrap: " + ex);
}

app.Run();
