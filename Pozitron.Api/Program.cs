using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Pozitron.Api.Data;
using Pozitron.Api.Entitites;
using Pozitron.Api.Hubs;
using BC = BCrypt.Net.BCrypt;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? Environment.GetEnvironmentVariable("DATABASE_URL");

    if (connectionString != null && connectionString.StartsWith("postgresql://"))
    {
        var uri = new Uri(connectionString);
        var userInfo = uri.UserInfo.Split(':');
        connectionString = $"Host={uri.Host};Port={uri.Port};Database={uri.AbsolutePath.TrimStart('/')};Username={userInfo[0]};Password={userInfo[1]};SSL Mode=Require;Trust Server Certificate=true";
    }

    options.UseNpgsql(connectionString);
});

builder.Services.AddSignalR();
builder.Services.AddScoped<Pozitron.Api.Services.WebPushService>();
builder.Services.AddSingleton<Pozitron.Api.Services.IMessageModerationService, Pozitron.Api.Services.MessageModerationService>();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowVite", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddControllers();

var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.ASCII.GetBytes(jwtSettings["Key"]!);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                context.Token = accessToken;
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    db.Database.Migrate();

    var generalChatId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    var allUsers = db.Users.ToList();
    foreach (var user in allUsers)
    {
        var alreadyMember = db.ChatMembers
            .Any(cm => cm.ChatId == generalChatId && cm.UserId == user.Id);
        if (!alreadyMember)
        {
            db.ChatMembers.Add(new ChatMember
            {
                ChatId = generalChatId,
                UserId = user.Id,
                UnreadCount = 0
            });
        }
    }
    db.SaveChanges();

    if (!db.Chats.Any(c => c.Type == ChatType.General))
    {
        db.Chats.Add(new Chat
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            Type = ChatType.General,
            Name = "Общий канал"
        });
        db.SaveChanges();
    }

    if (!db.Users.Any(u => u.Role == UserRole.Admin))
    {
        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Username = "Administrator",
            PasswordHash = BC.HashPassword("oJmFSvg1BH91"),
            DisplayName = "Administrator",
            Role = UserRole.Admin,
            CreatedAt = DateTime.UtcNow
        });
        db.SaveChanges();
    }
}

app.UseResponseCompression();
app.UseDefaultFiles();

// 1. Фронтенд — JS, CSS, иконки из wwwroot
app.UseStaticFiles();

// 2. Uploads из Volume — стикеры, аватарки публично
//    Attachments блокируем — они отдаются через /api/files/ с авторизацией
var uploadPath = Environment.GetEnvironmentVariable("UPLOAD_PATH")
    ?? Path.Combine(app.Environment.WebRootPath ?? "", "uploads");

if (Directory.Exists(uploadPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadPath),
        RequestPath = "/uploads",
        OnPrepareResponse = ctx =>
        {
            var path = ctx.File.PhysicalPath?.Replace("\\", "/") ?? "";
            if (path.Contains("/attachments/"))
            {
                ctx.Context.Response.StatusCode = 403;
                ctx.Context.Response.ContentLength = 0;
                ctx.Context.Response.Body = Stream.Null;
            }
            else
            {
                ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=604800";
            }
        }
    });
}

app.UseRouting();
app.UseCors("AllowVite");
app.UseAuthentication();
app.UseAuthorization();
app.UseHttpsRedirection();
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");
app.MapFallbackToFile("index.html");
app.Run();