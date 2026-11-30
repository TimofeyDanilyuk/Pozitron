using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pozitron.Api.Data;
using WebPush;

namespace Pozitron.Api.Services;

public class WebPushService
{
    private readonly AppDbContext _context;
    private readonly IServiceScopeFactory _scopeFactory;
    private static readonly object _lock = new();
    private static VapidDetails? _vapid;

    public WebPushService(AppDbContext context, IServiceScopeFactory scopeFactory)
    {
        _context = context;
        _scopeFactory = scopeFactory;
    }

    public void EnqueuePushToChatMembers(Guid chatId, Guid senderId, string title, string body, string? iconUrl = null)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<WebPushService>();
                await svc.SendPushToChatMembersAsync(chatId, senderId, title, body, iconUrl);
            }
            catch { /* ignore */ }
        });
    }

    public static VapidDetails GetVapidDetails()
    {
        if (_vapid != null) return _vapid;
        lock (_lock)
        {
            if (_vapid != null) return _vapid;
            var path = Path.Combine(AppContext.BaseDirectory, "vapid.json");
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (data != null && data.TryGetValue("publicKey", out var pub) && data.TryGetValue("privateKey", out var priv))
                {
                    _vapid = new VapidDetails("mailto:admin@pozitron.app", pub, priv);
                    return _vapid;
                }
            }
            var keys = VapidHelper.GenerateVapidKeys();
            File.WriteAllText(path, JsonSerializer.Serialize(new { publicKey = keys.PublicKey, privateKey = keys.PrivateKey }));
            _vapid = new VapidDetails("mailto:admin@pozitron.app", keys.PublicKey, keys.PrivateKey);
            return _vapid;
        }
    }

    public async Task SendPushToChatMembersAsync(Guid chatId, Guid senderId, string title, string body, string? iconUrl = null)
    {
        var memberIds = await _context.ChatMembers
            .AsNoTracking()
            .Where(cm => cm.ChatId == chatId && cm.UserId != senderId)
            .Select(cm => cm.UserId)
            .ToListAsync();

        if (memberIds.Count == 0) return;

        var subs = await _context.PushSubscriptions
            .Where(s => memberIds.Contains(s.UserId))
            .ToListAsync();

        if (subs.Count == 0) return;

        var vapid = GetVapidDetails();
        var client = new WebPushClient();
        var payload = JsonSerializer.Serialize(new { title, body, icon = iconUrl, chatId = chatId.ToString() });
        var expiredIds = new List<Guid>();

        foreach (var sub in subs)
        {
            try
            {
                var pushSub = new PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth);
                await client.SendNotificationAsync(pushSub, payload, vapid);
            }
            catch (WebPushException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Gone || ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                Console.WriteLine($"[WebPush] Expired subscription {sub.Id}: {ex.StatusCode}");
                expiredIds.Add(sub.Id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WebPush] Error sending to {sub.Endpoint}: {ex.Message}");
            }
        }

        if (expiredIds.Count > 0)
        {
            var toRemove = subs.Where(s => expiredIds.Contains(s.Id)).ToList();
            _context.PushSubscriptions.RemoveRange(toRemove);
            await _context.SaveChangesAsync();
        }
    }
}
