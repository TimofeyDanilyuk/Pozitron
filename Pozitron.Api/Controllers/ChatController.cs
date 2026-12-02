using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pozitron.Api.Data;
using Pozitron.Api.Entitites;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using Pozitron.Api.Hubs;
using Pozitron.Api.Services;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IHubContext<ChatHub> _hub;
    private readonly IWebHostEnvironment _environment;
    private readonly WebPushService _push;

    public ChatController(AppDbContext context, IHubContext<ChatHub> hub, IWebHostEnvironment environment, WebPushService push)
    {
        _context = context;
        _hub = hub;
        _environment = environment;
        _push = push;
    }

    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    [HttpGet]
    public async Task<IActionResult> GetChats()
    {
        var userId = CurrentUserId;

        var general = await _context.ChatMembers
            .AsNoTracking()
            .Where(cm => cm.UserId == userId && (cm.Chat!.Type == ChatType.General || cm.Chat!.Type == ChatType.Group))
            .Select(cm => new ChatDto
            {
                Id = cm.Chat!.Id,
                Type = cm.Chat.Type,
                Name = cm.Chat.Name,
                AvatarUrl = cm.Chat.AvatarUrl,
                UnreadCount = cm.UnreadCount,
                IsPinned = cm.IsPinned,
                MyRole = (int)cm.Role,
                LastMessage = cm.Chat.Messages
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => m.Content)
                    .FirstOrDefault()
            })
            .ToListAsync();

        var dms = await _context.ChatMembers
            .Where(cm => cm.UserId == userId && cm.Chat!.Type == ChatType.Direct)
            .Include(cm => cm.Chat)
                .ThenInclude(c => c!.Members)
                    .ThenInclude(m => m.User)
            .Select(cm => new ChatDto
            {
                Id = cm.Chat!.Id,
                Type = cm.Chat.Type,
                Name = cm.Chat.Members
                    .Where(m => m.UserId != userId)
                    .Select(m => m.User!.Username)
                    .FirstOrDefault(),
                AvatarUrl = cm.Chat.Members
                    .Where(m => m.UserId != userId)
                    .Select(m => m.User!.AvatarUrl)
                    .FirstOrDefault(),
                UnreadCount = cm.UnreadCount,
                IsPinned = cm.IsPinned,
                MyRole = (int)cm.Role,
                LastMessage = cm.Chat.Messages
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => m.Content)
                    .FirstOrDefault(),
                IsContact = _context.UserContacts
                    .Any(uc => uc.UserId == userId && uc.ContactId == cm.Chat.Members
                        .Where(m => m.UserId != userId)
                        .Select(m => m.UserId)
                        .FirstOrDefault())
            })
            .ToListAsync();

        return Ok(general.Concat(dms));
    }

    [HttpGet("{chatId}/messages")]
    public async Task<IActionResult> GetMessages(Guid chatId, [FromQuery] int skip = 0, [FromQuery] int take = 200)
    {
        var messages = await _context.Messages
            .AsNoTracking()
            .Where(m => m.ChatId == chatId)
            .OrderByDescending(m => m.SentAt)
            .Skip(skip)
            .Take(take)
            .Include(m => m.User)
            .Include(m => m.Reactions)
            .Select(m => new MessageDto
            {
                Id = m.Id,
                Content = m.Content,
                AttachmentUrl = m.AttachmentUrl,
                Type = m.Type.ToString(),
                PackId = m.Type == MessageType.Sticker
                    ? _context.Stickers
                        .Where(s => s.Id.ToString() == m.Content)
                        .Select(s => (Guid?)s.PackId)
                        .FirstOrDefault()
                    : null,
                SentAt = m.SentAt,
                EditedAt = m.EditedAt,
                UserId = m.UserId,
                Username = m.User!.Username,
                AvatarUrl = m.User.AvatarUrl,
                EmojiPrefix = m.User.EmojiPrefix,
                IsRead = m.IsRead,
                IsPinned = m.IsPinned,
                ReplyToMessageId = m.ReplyToMessageId,
                ReplyToContent = m.ReplyToContent,
                ReplyToUsername = m.ReplyToUsername,
                Reactions = m.Reactions
                    .GroupBy(r => r.Emoji)
                    .Select(g => new ReactionDto
                    {
                        Emoji = g.Key,
                        Count = g.Count(),
                        UserIds = g.Select(r => r.UserId).ToList()
                    })
                    .ToList()
            })
            .ToListAsync();

        return Ok(messages.OrderBy(m => m.SentAt));
    }

    [HttpPost("dm/{targetUserId}")]
    public async Task<IActionResult> GetOrCreateDm(Guid targetUserId)
    {
        var userId = CurrentUserId;

        var existing = await _context.ChatMembers
            .Where(cm => cm.UserId == userId)
            .Select(cm => cm.ChatId)
            .ToListAsync();

        var targetChats = await _context.ChatMembers
            .Where(cm => cm.UserId == targetUserId && existing.Contains(cm.ChatId))
            .Include(cm => cm.Chat)
            .Where(cm => cm.Chat!.Type == ChatType.Direct)
            .Select(cm => cm.Chat!)
            .FirstOrDefaultAsync();

        if (targetChats != null)
            return Ok(new { id = targetChats.Id });

        var chat = new Chat { Id = Guid.NewGuid(), Type = ChatType.Direct };
        chat.Members.Add(new ChatMember { ChatId = chat.Id, UserId = userId });
        chat.Members.Add(new ChatMember { ChatId = chat.Id, UserId = targetUserId });

        _context.Chats.Add(chat);
        await _context.SaveChangesAsync();

        var currentUser = await _context.Users.FindAsync(userId);
        var targetUser = await _context.Users.FindAsync(targetUserId);

        var targetUserIdStr = targetUserId.ToString();
        if (ChatHub.OnlineUsers.TryGetValue(targetUserIdStr, out var targetConnectionId))
        {
            await _hub.Clients.Client(targetConnectionId).SendAsync("NewDmChat", new
            {
                id = chat.Id,
                type = ChatType.Direct,
                name = currentUser?.Username,
                avatarUrl = currentUser?.AvatarUrl,
                lastMessage = (string?)null
            });
        }

        var currentUserIdStr = userId.ToString();
        if (ChatHub.OnlineUsers.TryGetValue(currentUserIdStr, out var currentConnectionId))
        {
            await _hub.Clients.Client(currentConnectionId).SendAsync("NewDmChat", new
            {
                id = chat.Id,
                type = ChatType.Direct,
                name = targetUser?.Username,
                avatarUrl = targetUser?.AvatarUrl,
                lastMessage = (string?)null
            });
        }

        return Ok(new { id = chat.Id });
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] string? search)
    {
        var userId = CurrentUserId;
        var query = _context.Users.Where(u => u.Id != userId);

        if (!string.IsNullOrEmpty(search))
            query = query.Where(u => u.Username.Contains(search));

        var users = await query
            .Select(u => new { u.Id, u.Username, u.AvatarUrl, u.EmojiPrefix })
            .ToListAsync();

        return Ok(users);
    }

    [HttpPost("{chatId}/read")]
    public async Task<IActionResult> MarkAsRead(Guid chatId)
    {
        var userId = CurrentUserId;

        var member = await _context.ChatMembers
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);

        if (member != null)
            member.UnreadCount = 0;

        var unreadMessages = await _context.Messages
            .Where(m => m.ChatId == chatId && m.UserId != userId && !m.IsRead)
            .ToListAsync();

        foreach (var msg in unreadMessages)
            msg.IsRead = true;

        await _context.SaveChangesAsync();

        var senderIds = unreadMessages.Select(m => m.UserId.ToString()).Distinct().ToList();
        foreach (var senderId in senderIds)
        {
            if (ChatHub.OnlineUsers.TryGetValue(senderId, out var connId))
                await _hub.Clients.Client(connId).SendAsync("MessagesRead", new { chatId = chatId.ToString() });
        }

        var chat = await _context.Chats.FindAsync(chatId);
        if (chat?.Type == ChatType.General)
        {
            await _hub.Clients.Group(chatId.ToString()).SendAsync("MessagesRead", new { chatId = chatId.ToString() });
        }

        return Ok();
    }

    [HttpPut("{chatId}/messages/{messageId}")]
    public async Task<IActionResult> EditMessage(Guid chatId, Guid messageId, [FromBody] EditMessageRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Content)) return BadRequest("Текст не может быть пустым");
        var userId = CurrentUserId;
        var message = await _context.Messages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChatId == chatId);

        if (message == null) return NotFound();
        if (message.UserId != userId) return Forbid();
        if (message.Type != MessageType.Text) return BadRequest("Редактировать можно только текстовые сообщения");

        message.Content = req.Content.Trim();
        message.EditedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _hub.Clients.Group(chatId.ToString()).SendAsync("MessageEdited", new
        {
            chatId = chatId.ToString(),
            messageId = messageId.ToString(),
            content = message.Content,
            editedAt = message.EditedAt
        });

        return Ok(new { content = message.Content, editedAt = message.EditedAt });
    }

    [HttpDelete("{chatId}/messages/{messageId}")]
    public async Task<IActionResult> DeleteMessage(Guid chatId, Guid messageId)
    {
        var userId = CurrentUserId;
        var message = await _context.Messages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChatId == chatId);

        if (message == null) return NotFound();

        if (message.UserId != userId)
        {
            var member = await _context.ChatMembers.AsNoTracking()
                .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
            if (member == null || member.Role < GroupRole.Editor) return Forbid();
        }

        _context.Messages.Remove(message);
        await _context.SaveChangesAsync();

        await _hub.Clients.Group(chatId.ToString()).SendAsync("MessagesDeleted", new
        {
            chatId = chatId.ToString(),
            messageIds = new[] { messageId.ToString() }
        });

        return Ok();
    }

    [HttpPost("group")]
    public async Task<IActionResult> CreateGroup([FromForm] string name, [FromForm] string membersJson, IFormFile? avatar)
    {
        if (string.IsNullOrWhiteSpace(name)) return BadRequest("Укажите название группы");
        var userId = CurrentUserId;

        string? avatarUrl = null;
        if (avatar != null && avatar.Length > 0)
        {
            var rootPath = Environment.GetEnvironmentVariable("UPLOAD_PATH")
                ?? Path.Combine(_environment.WebRootPath ?? Directory.GetCurrentDirectory(), "uploads");
            var folderPath = Path.Combine(rootPath, "avatars");
            if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);
            var ext = Path.GetExtension(avatar.FileName).ToLower();
            if (string.IsNullOrEmpty(ext)) ext = ".jpg";
            var fileName = $"{Guid.NewGuid()}{ext}";
            using (var stream = new FileStream(Path.Combine(folderPath, fileName), FileMode.Create))
                await avatar.CopyToAsync(stream);
            avatarUrl = $"/uploads/avatars/{fileName}";
        }

        var chat = new Chat
        {
            Id = Guid.NewGuid(),
            Type = ChatType.Group,
            Name = name.Trim(),
            AvatarUrl = avatarUrl,
            CreatedAt = DateTime.UtcNow
        };
        _context.Chats.Add(chat);
        _context.ChatMembers.Add(new ChatMember
        {
            ChatId = chat.Id,
            UserId = userId,
            Role = GroupRole.Admin
        });

        if (!string.IsNullOrWhiteSpace(membersJson))
        {
            var parsed = System.Text.Json.JsonSerializer.Deserialize<List<GroupMemberDto>>(membersJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (parsed != null)
            {
                foreach (var m in parsed.Where(x => x.UserId != userId).DistinctBy(x => x.UserId))
                {
                    _context.ChatMembers.Add(new ChatMember
                    {
                        ChatId = chat.Id,
                        UserId = m.UserId,
                        Role = Enum.IsDefined(typeof(GroupRole), m.Role) ? (GroupRole)m.Role : GroupRole.Member
                    });
                }
            }
        }

        await _context.SaveChangesAsync();
        return Ok(new { id = chat.Id, name = chat.Name, avatarUrl = chat.AvatarUrl, type = chat.Type });
    }

    [HttpPost("{chatId}/pin")]
    public async Task<IActionResult> TogglePinChat(Guid chatId)
    {
        var member = await _context.ChatMembers
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == CurrentUserId);
        if (member == null) return NotFound();

        member.IsPinned = !member.IsPinned;
        await _context.SaveChangesAsync();
        return Ok(new { isPinned = member.IsPinned });
    }

    [HttpPost("{chatId}/messages/{messageId}/pin")]
    public async Task<IActionResult> TogglePinMessage(Guid chatId, Guid messageId)
    {
        var message = await _context.Messages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChatId == chatId);

        if (message == null) return NotFound();

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var chatObj = await _context.Chats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == chatId);
        if (chatObj?.Type == ChatType.Group)
        {
            var member = await _context.ChatMembers.AsNoTracking()
                .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
            if (member == null || member.Role < GroupRole.Editor) return Forbid();
        }

        message.IsPinned = !message.IsPinned;
        await _context.SaveChangesAsync();

        await _hub.Clients.Group(chatId.ToString()).SendAsync("MessagePinned", new
        {
            chatId = chatId.ToString(),
            messageId = messageId.ToString(),
            isPinned = message.IsPinned
        });

        return Ok(new { isPinned = message.IsPinned });
    }

    [HttpDelete("{chatId}/messages")]
    public async Task<IActionResult> DeleteMessages(Guid chatId, [FromBody] List<Guid> messageIds)
    {
        var userId = CurrentUserId;
        var member = await _context.ChatMembers.AsNoTracking()
            .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        var canModerate = member != null && member.Role >= GroupRole.Editor;

        var messages = await _context.Messages
            .Where(m => m.ChatId == chatId && messageIds.Contains(m.Id) && (canModerate || m.UserId == userId))
            .ToListAsync();

        if (messages.Count == 0) return NotFound();

        _context.Messages.RemoveRange(messages);
        await _context.SaveChangesAsync();

        var deletedIds = messages.Select(m => m.Id.ToString()).ToList();
        await _hub.Clients.Group(chatId.ToString()).SendAsync("MessagesDeleted", new
        {
            chatId = chatId.ToString(),
            messageIds = deletedIds
        });

        return Ok();
    }
    [HttpPost("{chatId}/upload")]
    public async Task<IActionResult> UploadAttachment(Guid chatId, IFormFile file, [FromForm] string? replyToMessageId = null)
    {
        var userId = CurrentUserId;
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return Unauthorized();

        // Проверяем что юзер участник чата
        var isMember = await _context.ChatMembers
            .AnyAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (!isMember) return Forbid();

        var ct = file.ContentType.ToLower();
        var isAllowed = (ct.StartsWith("image/") && new[] { "png", "jpeg", "gif", "webp" }.Any(e => ct.Contains(e)))
                     || (ct.StartsWith("video/") && new[] { "mp4", "webm" }.Any(e => ct.Contains(e)))
                     || ct.StartsWith("audio/");
        if (!isAllowed)
            return BadRequest("Разрешены только изображения, видео и аудио");

        if (file.Length > 50 * 1024 * 1024)
            return BadRequest("Файл слишком большой (макс. 50MB)");

        var rootPath = Environment.GetEnvironmentVariable("UPLOAD_PATH")
            ?? Path.Combine(_environment.WebRootPath ?? Directory.GetCurrentDirectory(), "uploads");
        var folderPath = Path.Combine(rootPath, "attachments", chatId.ToString());
        if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

        var extension = Path.GetExtension(file.FileName).ToLower();
        var fileName = $"{Guid.NewGuid()}{extension}";
        var filePath = Path.Combine(folderPath, fileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
            await file.CopyToAsync(stream);

        var scheme = Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? Request.Scheme;
        var baseUrl = $"{scheme}://{Request.Host}";
        var attachmentUrl = $"{baseUrl}/api/files/{chatId}/{fileName}";

        var isVideo = ct.StartsWith("video/");
        var isAudio = ct.StartsWith("audio/");
        var messageType = isAudio ? MessageType.Voice
                        : isVideo ? MessageType.Video
                        : MessageType.Image;

        string? replyToContent = null;
        string? replyToUsername = null;
        Guid? replyToId = null;

        if (replyToMessageId != null && Guid.TryParse(replyToMessageId, out var replyGuid))
        {
            var replyMsg = await _context.Messages
                .Include(m => m.User)
                .FirstOrDefaultAsync(m => m.Id == replyGuid);

            if (replyMsg != null)
            {
                replyToId = replyMsg.Id;
                replyToContent = replyMsg.Type == MessageType.Text
                    ? replyMsg.Content
                    : replyMsg.Type == MessageType.Image ? "Изображение"
                    : replyMsg.Type == MessageType.Video ? "Видео"
                    : replyMsg.Type == MessageType.Sticker ? "Стикер"
                    : replyMsg.Content;
                replyToUsername = replyMsg.User?.Username;
            }
        }

        var message = new Message
        {
            Id = Guid.NewGuid(),
            ChatId = chatId,
            UserId = userId,
            Content = isAudio ? "Голосовое"
                    : isVideo ? "Видео"
                    : "Изображение",
            AttachmentUrl = attachmentUrl,
            Type = messageType,
            SentAt = DateTime.UtcNow,
            ReplyToMessageId = replyToId,
            ReplyToContent = replyToContent,
            ReplyToUsername = replyToUsername
        };

        _context.Messages.Add(message);

        var members = await _context.ChatMembers
            .Where(cm => cm.ChatId == chatId && cm.UserId != userId)
            .ToListAsync();

        foreach (var member in members)
            member.UnreadCount++;

        await _context.SaveChangesAsync();

        await _hub.Clients.Group(chatId.ToString()).SendAsync("ReceiveMessage", new
        {
            id = message.Id,
            chatId = chatId.ToString(),
            content = message.Content,
            attachmentUrl,
            type = messageType.ToString(),
            sentAt = message.SentAt,
            userId = message.UserId,
            username = user.Username,
            avatarUrl = user.AvatarUrl,
            emojiPrefix = user.EmojiPrefix,
            isRead = false,
            replyToMessageId = replyToId,
            replyToContent,
            replyToUsername
        });

        foreach (var member in members)
        {
            var memberIdStr = member.UserId.ToString();
            if (ChatHub.OnlineUsers.TryGetValue(memberIdStr, out var connId))
            {
                await _context.Entry(member).ReloadAsync();
                await _hub.Clients.Client(connId).SendAsync("UnreadUpdated", new
                {
                    chatId = chatId.ToString(),
                    unreadCount = member.UnreadCount
                });
            }
        }

        _push.EnqueuePushToChatMembers(chatId, userId, user?.Username ?? "Pozitron", message.Content ?? "Вложение", user?.AvatarUrl);

        return Ok(new { message.Id, attachmentUrl, type = messageType.ToString() });
    }
}

public record ChatDto
{
    public Guid Id { get; set; }
    public ChatType Type { get; set; }
    public string? Name { get; set; }
    public string? AvatarUrl { get; set; }
    public int UnreadCount { get; set; }
    public bool IsPinned { get; set; }
    public int MyRole { get; set; }
    public string? LastMessage { get; set; }
    public bool IsContact { get; set; }
}

public record ReactionDto
{
    public string Emoji { get; set; } = "";
    public int Count { get; set; }
    public List<Guid> UserIds { get; set; } = new();
}

public record MessageDto
{
    public Guid Id { get; set; }
    public string? Content { get; set; }
    public string? AttachmentUrl { get; set; }
    public string? Type { get; set; }
    public Guid? PackId { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? EditedAt { get; set; }
    public Guid UserId { get; set; }
    public string? Username { get; set; }
    public string? AvatarUrl { get; set; }
    public string? EmojiPrefix { get; set; }
    public bool IsRead { get; set; }
    public bool IsPinned { get; set; }
    public Guid? ReplyToMessageId { get; set; }
    public string? ReplyToContent { get; set; }
    public string? ReplyToUsername { get; set; }
    public List<ReactionDto> Reactions { get; set; } = new();
}

public class EditMessageRequest
{
    public string Content { get; set; } = string.Empty;
}

public class GroupMemberDto
{
    public Guid UserId { get; set; }
    public int Role { get; set; }
}