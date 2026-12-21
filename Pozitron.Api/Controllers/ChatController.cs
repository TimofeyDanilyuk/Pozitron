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
    private readonly IMessageModerationService _moderation;

    public ChatController(
        AppDbContext context,
        IHubContext<ChatHub> hub,
        IWebHostEnvironment environment,
        WebPushService push,
        IMessageModerationService moderation)
    {
        _context = context;
        _hub = hub;
        _environment = environment;
        _push = push;
        _moderation = moderation;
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
                MemberCount = cm.Chat.Members.Count,
                PinnedMessage = cm.Chat.Messages
                    .Where(m => m.IsPinned)
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => new PinnedMessageDto { Id = m.Id, Content = m.Content ?? "Вложение" })
                    .FirstOrDefault(),
                LastMessage = cm.Chat.Messages
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => m.Content)
                    .FirstOrDefault(),
                LastMessageAt = cm.Chat.Messages
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => (DateTime?)m.SentAt)
                    .FirstOrDefault()
            })
            .ToListAsync();

        var contactIds = (await _context.UserContacts
            .AsNoTracking()
            .Where(uc => uc.UserId == userId)
            .Select(uc => uc.ContactId)
            .ToListAsync()).ToHashSet();

        var dmRows = await _context.ChatMembers
            .AsNoTracking()
            .Where(cm => cm.UserId == userId && cm.Chat!.Type == ChatType.Direct)
            .Select(cm => new
            {
                cm.Chat!.Id,
                cm.Chat.Type,
                cm.UnreadCount,
                cm.IsPinned,
                cm.Role,
                OtherUserId = cm.Chat.Members
                    .Where(m => m.UserId != userId)
                    .Select(m => m.UserId)
                    .FirstOrDefault(),
                Name = cm.Chat.Members
                    .Where(m => m.UserId != userId)
                    .Select(m => m.User!.Username)
                    .FirstOrDefault(),
                AvatarUrl = cm.Chat.Members
                    .Where(m => m.UserId != userId)
                    .Select(m => m.User!.AvatarUrl)
                    .FirstOrDefault(),
                PinnedMessage = cm.Chat.Messages
                    .Where(m => m.IsPinned)
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => new PinnedMessageDto { Id = m.Id, Content = m.Content ?? "Вложение" })
                    .FirstOrDefault(),
                LastMessage = cm.Chat.Messages
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => m.Content)
                    .FirstOrDefault(),
                LastMessageAt = cm.Chat.Messages
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => (DateTime?)m.SentAt)
                    .FirstOrDefault(),
                OtherUserLastSeenAt = cm.Chat.Members
                    .Where(m => m.UserId != userId)
                    .Select(m => m.User!.LastSeenAt)
                    .FirstOrDefault()
            })
            .ToListAsync();

        var dms = dmRows.Select(r => new ChatDto
        {
            Id = r.Id,
            Type = r.Type,
            Name = r.Name,
            AvatarUrl = r.AvatarUrl,
            UnreadCount = r.UnreadCount,
            IsPinned = r.IsPinned,
            MyRole = (int)r.Role,
            MemberCount = 2,
            PinnedMessage = r.PinnedMessage,
            LastMessage = r.LastMessage,
            LastMessageAt = r.LastMessageAt,
            OtherUserLastSeenAt = r.OtherUserLastSeenAt,
            OtherUserId = r.OtherUserId == Guid.Empty ? null : r.OtherUserId,
            IsContact = r.OtherUserId != Guid.Empty && contactIds.Contains(r.OtherUserId)
        });

        return Ok(general.Concat(dms));
    }

    [HttpGet("{chatId}/messages")]
    public async Task<IActionResult> GetMessages(Guid chatId, [FromQuery] int skip = 0, [FromQuery] int take = 200)
    {
        var userId = CurrentUserId;
        var isMember = await _context.ChatMembers
            .AnyAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (!isMember) return Forbid();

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
                ChatId = m.ChatId,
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

        var newContent = req.Content.Trim();
        var chat = await _context.Chats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == chatId);
        if (chat != null && chat.Type != ChatType.Direct && chat.AutoModerationEnabled)
        {
            var moderation = await _moderation.EvaluateAsync(newContent, chat.ModerationThreshold, chat.BlockProfanity);
            if (moderation.IsUnwanted)
            {
                var username = await _context.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => u.Username)
                    .FirstOrDefaultAsync() ?? "unknown";
                var preview = newContent.Length > 160 ? newContent[..160] + "…" : newContent;
                _context.ModerationLogs.Add(new ModerationLog
                {
                    ChatId = chatId,
                    UserId = userId,
                    Username = username,
                    ContentPreview = preview,
                    Category = moderation.Category,
                    Score = moderation.Score,
                    Reason = moderation.Reason,
                    CreatedAt = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
                return BadRequest($"Сообщение отклонено: {moderation.Reason} (риск {moderation.Score:0.00})");
            }
        }

        message.Content = newContent;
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

    private async Task<string?> SaveAvatarAsync(IFormFile? avatar)
    {
        if (avatar == null || avatar.Length == 0) return null;
        var rootPath = Environment.GetEnvironmentVariable("UPLOAD_PATH")
            ?? Path.Combine(_environment.WebRootPath ?? Directory.GetCurrentDirectory(), "uploads");
        var folderPath = Path.Combine(rootPath, "avatars");
        if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);
        var ext = Path.GetExtension(avatar.FileName).ToLower();
        if (string.IsNullOrEmpty(ext)) ext = ".jpg";
        var fileName = $"{Guid.NewGuid()}{ext}";
        using (var stream = new FileStream(Path.Combine(folderPath, fileName), FileMode.Create))
            await avatar.CopyToAsync(stream);
        return $"/uploads/avatars/{fileName}";
    }

    private async Task NotifyUsersChatsUpdated(IEnumerable<Guid> userIds)
    {
        foreach (var uid in userIds.Distinct())
        {
            if (ChatHub.OnlineUsers.TryGetValue(uid.ToString(), out var connId))
            {
                await _hub.Clients.Client(connId).SendAsync("ChatsUpdated");
            }
        }
    }

    private Message AddSystemMessage(Guid chatId, Guid actorUserId, string text)
    {
        var msg = new Message
        {
            Id = Guid.NewGuid(),
            ChatId = chatId,
            UserId = actorUserId,
            Content = text,
            Type = MessageType.System,
            SentAt = DateTime.UtcNow,
            IsRead = true
        };
        _context.Messages.Add(msg);
        return msg;
    }

    private async Task BroadcastSystemMessageAsync(Message message, User? actor)
    {
        await _hub.Clients.Group(message.ChatId.ToString()).SendAsync("ReceiveMessage", new
        {
            id = message.Id,
            chatId = message.ChatId.ToString(),
            content = message.Content,
            attachmentUrl = (string?)null,
            type = MessageType.System.ToString(),
            sentAt = message.SentAt,
            userId = message.UserId,
            username = actor?.Username ?? "Система",
            avatarUrl = actor?.AvatarUrl,
            emojiPrefix = actor?.EmojiPrefix,
            isRead = true
        });
    }

    private static string FormatGroupRole(GroupRole role) => role switch
    {
        GroupRole.Admin => "Администратор",
        GroupRole.Editor => "Редактор",
        _ => "Участник"
    };

    [HttpPost("group")]
    public async Task<IActionResult> CreateGroup([FromForm] string name, [FromForm] string membersJson, IFormFile? avatar)
    {
        if (string.IsNullOrWhiteSpace(name)) return BadRequest("Укажите название группы");
        var userId = CurrentUserId;
        var actor = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        var avatarUrl = await SaveAvatarAsync(avatar);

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

        var addedUserIds = new List<Guid> { userId };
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
                    addedUserIds.Add(m.UserId);
                }
            }
        }

        var actorName = actor?.Username ?? "Пользователь";
        AddSystemMessage(chat.Id, userId, $"{actorName} создал(а) группу «{chat.Name}»");

        await _context.SaveChangesAsync();
        await NotifyUsersChatsUpdated(addedUserIds.Where(id => id != userId));
        return Ok(new { id = chat.Id, name = chat.Name, avatarUrl = chat.AvatarUrl, type = chat.Type, myRole = (int)GroupRole.Admin });
    }

    [HttpGet("{chatId}/group")]
    public async Task<IActionResult> GetGroupDetails(Guid chatId)
    {
        var userId = CurrentUserId;
        var chat = await _context.Chats
            .AsNoTracking()
            .Include(c => c.Members)
                .ThenInclude(cm => cm.User)
            .FirstOrDefaultAsync(c => c.Id == chatId && c.Type == ChatType.Group);

        if (chat == null) return NotFound();
        var me = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (me == null) return Forbid();

        return Ok(new
        {
            id = chat.Id,
            name = chat.Name,
            avatarUrl = chat.AvatarUrl,
            myRole = (int)me.Role,
            autoModerationEnabled = chat.AutoModerationEnabled,
            moderationThreshold = chat.ModerationThreshold,
            blockProfanity = chat.BlockProfanity,
            inviteCode = chat.InviteCode,
            members = chat.Members
                .OrderByDescending(m => m.Role)
                .ThenBy(m => m.User!.Username)
                .Select(m => new
                {
                    userId = m.UserId,
                    username = m.User!.Username,
                    avatarUrl = m.User.AvatarUrl,
                    emojiPrefix = m.User.EmojiPrefix,
                    role = (int)m.Role
                })
        });
    }

    [HttpPut("{chatId}/group")]
    public async Task<IActionResult> UpdateGroup(Guid chatId, [FromForm] string? name, IFormFile? avatar)
    {
        var userId = CurrentUserId;
        var chat = await _context.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == chatId && c.Type == ChatType.Group);

        if (chat == null) return NotFound();
        var me = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (me == null || me.Role < GroupRole.Editor) return Forbid();

        var oldName = chat.Name;
        var nameChanged = !string.IsNullOrWhiteSpace(name) && name.Trim() != oldName;
        if (nameChanged)
            chat.Name = name!.Trim();

        var newAvatar = await SaveAvatarAsync(avatar);
        var avatarChanged = newAvatar != null;
        if (avatarChanged)
            chat.AvatarUrl = newAvatar;

        User? actor = null;
        Message? sysMsg = null;
        if (nameChanged || avatarChanged)
        {
            actor = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            var actorName = actor?.Username ?? "Пользователь";
            var text = nameChanged && avatarChanged
                ? $"{actorName} переименовал(а) группу в «{chat.Name}» и обновил(а) фото"
                : nameChanged
                    ? $"{actorName} переименовал(а) группу в «{chat.Name}»"
                    : $"{actorName} обновил(а) фото группы";
            sysMsg = AddSystemMessage(chatId, userId, text);
        }

        await _context.SaveChangesAsync();
        if (sysMsg != null)
            await BroadcastSystemMessageAsync(sysMsg, actor);
        await NotifyUsersChatsUpdated(chat.Members.Select(m => m.UserId));
        return Ok(new { id = chat.Id, name = chat.Name, avatarUrl = chat.AvatarUrl });
    }

    [HttpPost("{chatId}/group/members")]
    public async Task<IActionResult> AddGroupMember(Guid chatId, [FromBody] AddGroupMemberRequest req)
    {
        var userId = CurrentUserId;
        var chat = await _context.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == chatId && c.Type == ChatType.Group);

        if (chat == null) return NotFound();
        var me = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        if (chat.Members.Any(m => m.UserId == req.UserId))
            return BadRequest("Пользователь уже в группе");

        var targetUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == req.UserId);
        if (targetUser == null) return NotFound("Пользователь не найден");

        var role = Enum.IsDefined(typeof(GroupRole), req.Role) ? (GroupRole)req.Role : GroupRole.Member;
        _context.ChatMembers.Add(new ChatMember
        {
            ChatId = chatId,
            UserId = req.UserId,
            Role = role
        });

        var actor = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        var actorName = actor?.Username ?? "Администратор";
        var sysMsg = AddSystemMessage(chatId, userId, $"{actorName} добавил(а) {targetUser.Username} в группу");

        await _context.SaveChangesAsync();
        await BroadcastSystemMessageAsync(sysMsg, actor);
        await NotifyUsersChatsUpdated(chat.Members.Select(m => m.UserId).Append(req.UserId));
        return Ok();
    }

    [HttpPut("{chatId}/group/members/{targetUserId}")]
    public async Task<IActionResult> UpdateGroupMemberRole(Guid chatId, Guid targetUserId, [FromBody] UpdateGroupMemberRoleRequest req)
    {
        var userId = CurrentUserId;
        var chat = await _context.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == chatId && c.Type == ChatType.Group);

        if (chat == null) return NotFound();
        var me = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        var target = chat.Members.FirstOrDefault(m => m.UserId == targetUserId);
        if (target == null) return NotFound();
        if (!Enum.IsDefined(typeof(GroupRole), req.Role)) return BadRequest("Некорректная роль");

        var newRole = (GroupRole)req.Role;
        var roleChanged = target.Role != newRole;
        target.Role = newRole;

        User? actor = null;
        Message? sysMsg = null;
        if (roleChanged)
        {
            actor = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            var targetUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId);
            var actorName = actor?.Username ?? "Администратор";
            var targetName = targetUser?.Username ?? "участника";
            sysMsg = AddSystemMessage(chatId, userId, $"{actorName} изменил(а) роль {targetName} на «{FormatGroupRole(newRole)}»");
        }

        await _context.SaveChangesAsync();
        if (sysMsg != null)
            await BroadcastSystemMessageAsync(sysMsg, actor);
        await NotifyUsersChatsUpdated(new[] { targetUserId });
        return Ok(new { role = (int)target.Role });
    }

    [HttpDelete("{chatId}/group/members/{targetUserId}")]
    public async Task<IActionResult> RemoveGroupMember(Guid chatId, Guid targetUserId)
    {
        var userId = CurrentUserId;
        var chat = await _context.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == chatId && c.Type == ChatType.Group);

        if (chat == null) return NotFound();
        var me = chat.Members.FirstOrDefault(m => m.UserId == userId);
        if (me == null) return Forbid();

        var isSelf = targetUserId == userId;
        if (!isSelf && me.Role != GroupRole.Admin) return Forbid();

        var target = chat.Members.FirstOrDefault(m => m.UserId == targetUserId);
        if (target == null) return NotFound();

        var actor = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        var targetUser = isSelf ? actor : await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId);
        var actorName = actor?.Username ?? "Пользователь";
        var targetName = targetUser?.Username ?? "участника";
        var text = isSelf
            ? $"{actorName} покинул(а) группу"
            : $"{actorName} удалил(а) {targetName} из группы";
        var sysMsg = AddSystemMessage(chatId, userId, text);

        _context.ChatMembers.Remove(target);
        await _context.SaveChangesAsync();
        await BroadcastSystemMessageAsync(sysMsg, actor);
        await NotifyUsersChatsUpdated(chat.Members.Select(m => m.UserId).Append(targetUserId));
        return Ok();
    }

    [HttpPut("{chatId}/moderation")]
    public async Task<IActionResult> ToggleAutoModeration(Guid chatId, [FromBody] UpdateAutoModerationRequest req)
    {
        var userId = CurrentUserId;
        var me = await _context.ChatMembers.FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        var chat = await _context.Chats.FirstOrDefaultAsync(c => c.Id == chatId);
        if (chat == null) return NotFound();

        chat.AutoModerationEnabled = req.Enabled;
        if (req.Threshold.HasValue)
        {
            chat.ModerationThreshold = Math.Clamp(Math.Round(req.Threshold.Value, 2), 0.40, 0.90);
        }
        if (req.BlockProfanity.HasValue)
        {
            chat.BlockProfanity = req.BlockProfanity.Value;
        }
        await _context.SaveChangesAsync();
        return Ok(new
        {
            autoModerationEnabled = chat.AutoModerationEnabled,
            moderationThreshold = chat.ModerationThreshold,
            blockProfanity = chat.BlockProfanity
        });
    }

    [HttpGet("{chatId}/moderation/logs")]
    public async Task<IActionResult> GetModerationLogs(Guid chatId)
    {
        var userId = CurrentUserId;
        var me = await _context.ChatMembers.FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        var logs = await _context.ModerationLogs
            .AsNoTracking()
            .Where(l => l.ChatId == chatId)
            .OrderByDescending(l => l.CreatedAt)
            .Take(50)
            .Select(l => new
            {
                id = l.Id,
                userId = l.UserId,
                username = l.Username,
                contentPreview = l.ContentPreview,
                category = l.Category,
                score = l.Score,
                reason = l.Reason,
                isFalsePositive = l.IsFalsePositive,
                createdAt = l.CreatedAt
            })
            .ToListAsync();

        return Ok(logs);
    }

    [HttpPost("{chatId}/moderation/logs/{logId}/false-positive")]
    public async Task<IActionResult> ToggleFalsePositive(Guid chatId, Guid logId)
    {
        var userId = CurrentUserId;
        var me = await _context.ChatMembers.FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        var log = await _context.ModerationLogs.FirstOrDefaultAsync(l => l.Id == logId && l.ChatId == chatId);
        if (log == null) return NotFound();

        log.IsFalsePositive = !log.IsFalsePositive;
        await _context.SaveChangesAsync();

        return Ok(new { id = log.Id, isFalsePositive = log.IsFalsePositive });
    }

    [HttpGet("{chatId}/moderation/logs/export")]
    public async Task<IActionResult> ExportModerationLogsCsv(Guid chatId)
    {
        var userId = CurrentUserId;
        var me = await _context.ChatMembers.FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        var logs = await _context.ModerationLogs
            .AsNoTracking()
            .Where(l => l.ChatId == chatId)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("text,label,score,category,is_false_positive");
        foreach (var l in logs)
        {
            var escaped = l.ContentPreview.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ");
            var label = l.IsFalsePositive ? 0 : 1;
            sb.AppendLine($"\"{escaped}\",{label},{l.Score.ToString(System.Globalization.CultureInfo.InvariantCulture)},{l.Category},{(l.IsFalsePositive ? "true" : "false")}");
        }

        var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
        return File(bytes, "text/csv; charset=utf-8", $"moderation_{chatId:N}.csv");
    }

    [HttpPost("{chatId}/invite")]
    public async Task<IActionResult> GenerateInviteCode(Guid chatId)
    {
        var userId = CurrentUserId;
        var me = await _context.ChatMembers.FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (me == null || me.Role != GroupRole.Admin) return Forbid();

        var chat = await _context.Chats.FirstOrDefaultAsync(c => c.Id == chatId && c.Type == ChatType.Group);
        if (chat == null) return NotFound();

        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(8);
        chat.InviteCode = Convert.ToBase64String(bytes)
            .Replace("+", "-").Replace("/", "_").TrimEnd('=')[..10];
        await _context.SaveChangesAsync();

        return Ok(new { inviteCode = chat.InviteCode });
    }

    [HttpPost("join/{inviteCode}")]
    public async Task<IActionResult> JoinByInviteCode(string inviteCode)
    {
        if (string.IsNullOrWhiteSpace(inviteCode)) return BadRequest("Некорректный код приглашения");

        var userId = CurrentUserId;
        var chat = await _context.Chats.FirstOrDefaultAsync(c => c.Type == ChatType.Group && c.InviteCode == inviteCode);
        if (chat == null) return NotFound("Ссылка-приглашение недействительна или устарела");

        var exists = await _context.ChatMembers.AnyAsync(cm => cm.ChatId == chat.Id && cm.UserId == userId);
        if (exists) return Ok(new { chatId = chat.Id, alreadyMember = true });

        _context.ChatMembers.Add(new ChatMember
        {
            ChatId = chat.Id,
            UserId = userId,
            Role = GroupRole.Member
        });

        var actor = await _context.Users.FindAsync(userId);
        var actorName = actor?.Username ?? "Пользователь";
        var sysMsg = AddSystemMessage(chat.Id, userId, $"{actorName} присоединился(ась) по ссылке-приглашению");
        await _context.SaveChangesAsync();
        await BroadcastSystemMessageAsync(sysMsg, actor);

        return Ok(new { chatId = chat.Id, alreadyMember = false });
    }

    public record UpdateAutoModerationRequest(bool Enabled, double? Threshold = null, bool? BlockProfanity = null);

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
        var userId = CurrentUserId;
        var message = await _context.Messages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ChatId == chatId);

        if (message == null) return NotFound();

        var chatObj = await _context.Chats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == chatId);
        if (chatObj?.Type == ChatType.Group)
        {
            var member = await _context.ChatMembers.AsNoTracking()
                .FirstOrDefaultAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
            if (member == null || member.Role < GroupRole.Editor) return Forbid();
        }

        message.IsPinned = !message.IsPinned;
        await _context.SaveChangesAsync();

        var latestPinned = await _context.Messages
            .AsNoTracking()
            .Where(m => m.ChatId == chatId && m.IsPinned)
            .OrderByDescending(m => m.SentAt)
            .Select(m => new PinnedMessageDto { Id = m.Id, Content = m.Content ?? "Вложение" })
            .FirstOrDefaultAsync();

        await _hub.Clients.Group(chatId.ToString()).SendAsync("MessagePinned", new
        {
            chatId = chatId.ToString(),
            messageId = messageId.ToString(),
            isPinned = message.IsPinned,
            latestPinned
        });

        return Ok(new { isPinned = message.IsPinned, latestPinned });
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
    [RequestSizeLimit(52_428_800)]
    [HttpPost("{chatId}/upload")]
    public async Task<IActionResult> UploadAttachment(
        Guid chatId,
        IFormFile file,
        [FromForm] string? replyToMessageId = null,
        [FromForm] string? caption = null)
    {
        var userId = CurrentUserId;
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return Unauthorized();

        // Проверяем что юзер участник чата
        var isMember = await _context.ChatMembers
            .AnyAsync(cm => cm.ChatId == chatId && cm.UserId == userId);
        if (!isMember) return Forbid();

        var ct = (file.ContentType ?? "").ToLower();
        var ext = Path.GetExtension(file.FileName).ToLower();
        var allowedDocExtensions = new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".csv", ".md", ".json", ".zip", ".rar", ".7z", ".xml" };
        var isImage = ct.StartsWith("image/") && new[] { "png", "jpeg", "gif", "webp" }.Any(e => ct.Contains(e));
        var isVideo = ct.StartsWith("video/") && new[] { "mp4", "webm" }.Any(e => ct.Contains(e));
        var isAudio = ct.StartsWith("audio/");
        var isDocument = !isImage && !isVideo && !isAudio && allowedDocExtensions.Contains(ext);

        if (!isImage && !isVideo && !isAudio && !isDocument)
            return BadRequest("Неподдерживаемый тип файла");

        if (file.Length > 50 * 1024 * 1024)
            return BadRequest("Файл слишком большой (макс. 50MB)");

        if (!await HasValidMagicBytesAsync(file, ext))
            return BadRequest("Содержимое файла не соответствует его формату");

        var trimmedCaption = caption?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(trimmedCaption))
        {
            var chat = await _context.Chats.AsNoTracking().FirstOrDefaultAsync(c => c.Id == chatId);
            if (chat != null && chat.Type != ChatType.Direct && chat.AutoModerationEnabled)
            {
                var moderation = await _moderation.EvaluateAsync(trimmedCaption, chat.ModerationThreshold, chat.BlockProfanity);
                if (moderation.IsUnwanted)
                {
                    var preview = trimmedCaption.Length > 160 ? trimmedCaption[..160] + "…" : trimmedCaption;
                    _context.ModerationLogs.Add(new ModerationLog
                    {
                        ChatId = chatId,
                        UserId = userId,
                        Username = user.Username,
                        ContentPreview = preview,
                        Category = moderation.Category,
                        Score = moderation.Score,
                        Reason = moderation.Reason,
                        CreatedAt = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                    return BadRequest($"Подпись отклонена: {moderation.Reason} (риск {moderation.Score:0.00})");
                }
            }
        }

        var rootPath = Environment.GetEnvironmentVariable("UPLOAD_PATH")
            ?? Path.Combine(_environment.WebRootPath ?? Directory.GetCurrentDirectory(), "uploads");
        var folderPath = Path.Combine(rootPath, "attachments", chatId.ToString());
        if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

        var fileName = $"{Guid.NewGuid()}{ext}";
        var filePath = Path.Combine(folderPath, fileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
            await file.CopyToAsync(stream);

        var scheme = Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? Request.Scheme;
        var baseUrl = $"{scheme}://{Request.Host}";
        var attachmentUrl = $"{baseUrl}/api/files/{chatId}/{fileName}";

        var messageType = isAudio ? MessageType.Voice
                        : isVideo ? MessageType.Video
                        : isImage ? MessageType.Image
                        : MessageType.File;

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
                    : replyMsg.Type == MessageType.File ? (replyMsg.Content ?? "Файл")
                    : replyMsg.Content;
                replyToUsername = replyMsg.User?.Username;
            }
        }

        var safeOriginalName = Path.GetFileName(file.FileName);
        var message = new Message
        {
            Id = Guid.NewGuid(),
            ChatId = chatId,
            UserId = userId,
            Content = isAudio ? "Голосовое"
                    : (isVideo || isImage) ? trimmedCaption
                    : safeOriginalName,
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

    private static async Task<bool> HasValidMagicBytesAsync(IFormFile file, string ext)
    {
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".pdf"))
            return true;

        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length));
        if (read < 4) return false;

        return ext switch
        {
            ".png" => read >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
            ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".gif" => header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38,
            ".webp" => read >= 12
                && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
                && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            ".pdf" => header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46,
            _ => true
        };
    }
}

public record PinnedMessageDto
{
    public Guid Id { get; set; }
    public string Content { get; set; } = "";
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
    public int MemberCount { get; set; }
    public PinnedMessageDto? PinnedMessage { get; set; }
    public string? LastMessage { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public DateTime? OtherUserLastSeenAt { get; set; }
    public Guid? OtherUserId { get; set; }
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
    public Guid ChatId { get; set; }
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

public class AddGroupMemberRequest
{
    public Guid UserId { get; set; }
    public int Role { get; set; }
}

public class UpdateGroupMemberRoleRequest
{
    public int Role { get; set; }
}