namespace Campus_Bazaar_v1.DTOs;

public class ConversationItemDto
{
    public int ConversationId { get; set; }
    public string ConversationType { get; set; } = "Direct";
    public string? Title { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime JoinedAt { get; set; }
    public DateTime? LastReadAt { get; set; }
    public int ParticipantCount { get; set; }
    public string? LastMessagePreview { get; set; }
    public DateTime? LastMessageAt { get; set; }
}

public class CreateChatConversationDto
{
    public string ConversationType { get; set; } = "Direct";
    public string? Title { get; set; }
    public int? UserId { get; set; }
    public List<int> ParticipantUserIds { get; set; } = new();
}

public class MessageItemDto
{
    public int MessageId { get; set; }
    public int ConversationId { get; set; }
    public int SenderId { get; set; }
    public string? SenderName { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
    public string ModerationStatus { get; set; } = "Clean";
    public bool WarningIssued { get; set; }
    public string? WarningMessage { get; set; }
}

public class SendChatMessageDto
{
    public int ConversationId { get; set; }
    public int? SenderId { get; set; }
    public string Content { get; set; } = string.Empty;
}

public class AiAskRequestDto
{
    public string Question { get; set; } = string.Empty;
    public string? CourseContext { get; set; }
    public string? DepartmentCode { get; set; }
    public int? UserId { get; set; }
}

public class AiAskResponseDto
{
    public string Answer { get; set; } = string.Empty;
    public string Provider { get; set; } = "ML/RAG";
    public bool UsedFallback { get; set; }
    public string? Disclaimer { get; set; }
}

public class ReportResourceRequestDto
{
    public string Reason { get; set; } = string.Empty;
    public string? Details { get; set; }
    public int? ReporterId { get; set; }
}

public class UpdateUserStatusDto
{
    public string AccountStatus { get; set; } = "Active";
}

public class ResolveReportDto
{
    public string Resolution { get; set; } = "Resolved";
    public bool RemoveResource { get; set; }
    public string? AdminNotes { get; set; }
}

public class AdminLoginRequestDto
{
    public string AdminId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
