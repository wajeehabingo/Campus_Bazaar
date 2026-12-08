using System.Data;
using System.Security.Claims;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class ChatController : ControllerBase
{
    private readonly string _connectionString;
    private readonly PythonAnalyticsService _analyticsService;

    public ChatController(IConfiguration configuration, PythonAnalyticsService analyticsService)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusBazaarDb;Trusted_Connection=True;TrustServerCertificate=True;";
        _analyticsService = analyticsService;
    }

    [HttpGet("conversations")]
    public async Task<IActionResult> GetConversations([FromQuery] int? userId = null)
    {
        var currentUserId = ResolveUserId(userId);
        if (!currentUserId.HasValue || currentUserId.Value <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "User identifier is required.",
                data = (object?)null,
                errors = new[] { "Provide a valid Bearer token, ?userId=<id>, or X-User-Id header." }
            });
        }

        var list = new List<ConversationItemDto>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            SELECT
                c.ConversationId,
                c.ConversationType,
                c.Title,
                c.CreatedByUserId,
                c.CreatedAt,
                cp.JoinedAt,
                cp.LastReadAt,
                (
                    SELECT COUNT(1)
                    FROM dbo.ConversationParticipants cp2
                    WHERE cp2.ConversationId = c.ConversationId
                ) AS ParticipantCount,
                lastMsg.Content AS LastMessagePreview,
                lastMsg.SentAt AS LastMessageAt
            FROM dbo.Conversations c
            INNER JOIN dbo.ConversationParticipants cp ON c.ConversationId = cp.ConversationId
            OUTER APPLY (
                SELECT TOP 1 m.Content, m.SentAt
                FROM dbo.Messages m
                WHERE m.ConversationId = c.ConversationId
                ORDER BY m.SentAt DESC, m.MessageId DESC
            ) lastMsg
            WHERE cp.UserId = @UserId
            ORDER BY COALESCE(lastMsg.SentAt, c.CreatedAt) DESC, c.ConversationId DESC;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = currentUserId.Value;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new ConversationItemDto
            {
                ConversationId = reader.GetInt32(0),
                ConversationType = reader.GetString(1),
                Title = reader.IsDBNull(2) ? null : reader.GetString(2),
                CreatedByUserId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                CreatedAt = reader.GetDateTime(4),
                JoinedAt = reader.GetDateTime(5),
                LastReadAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                ParticipantCount = reader.GetInt32(7),
                LastMessagePreview = reader.IsDBNull(8) ? null : reader.GetString(8),
                LastMessageAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9)
            });
        }

        return Ok(new
        {
            success = true,
            message = "Conversations retrieved successfully.",
            data = list,
            errors = Array.Empty<string>()
        });
    }

    [HttpPost("conversations")]
    public async Task<IActionResult> CreateConversation([FromBody] CreateChatConversationDto request)
    {
        var creatorId = ResolveUserId(request.UserId);
        if (!creatorId.HasValue || creatorId.Value <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "Creator user identifier is required.",
                data = (object?)null,
                errors = new[] { "Provide a valid Bearer token, userId in body, or X-User-Id header." }
            });
        }

        var convType = string.IsNullOrWhiteSpace(request.ConversationType)
            ? "Direct"
            : request.ConversationType.Trim();

        if (convType is not ("Direct" or "Group" or "Assistant"))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid conversation type.",
                data = (object?)null,
                errors = new[] { "ConversationType must be 'Direct', 'Group', or 'Assistant'." }
            });
        }

        var participants = new HashSet<int> { creatorId.Value };
        foreach (var id in request.ParticipantUserIds)
        {
            if (id > 0) participants.Add(id);
        }

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        try
        {
            const string insertConv = @"
                INSERT INTO dbo.Conversations ([ConversationType], [Title], [CreatedByUserId])
                OUTPUT INSERTED.ConversationId, INSERTED.CreatedAt
                VALUES (@Type, @Title, @CreatedBy);";

            int convId;
            DateTime createdAt;

            await using (var cmd = new SqlCommand(insertConv, conn, tx))
            {
                cmd.Parameters.Add("@Type", SqlDbType.NVarChar, 30).Value = convType;
                cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 150).Value =
                    string.IsNullOrWhiteSpace(request.Title) ? DBNull.Value : request.Title.Trim();
                cmd.Parameters.Add("@CreatedBy", SqlDbType.Int).Value = creatorId.Value;

                await using var r = await cmd.ExecuteReaderAsync();
                await r.ReadAsync();
                convId = r.GetInt32(0);
                createdAt = r.GetDateTime(1);
            }

            const string insertPart = @"
                INSERT INTO dbo.ConversationParticipants ([ConversationId], [UserId])
                VALUES (@ConvId, @UserId);";

            foreach (var pid in participants)
            {
                await using var pCmd = new SqlCommand(insertPart, conn, tx);
                pCmd.Parameters.Add("@ConvId", SqlDbType.Int).Value = convId;
                pCmd.Parameters.Add("@UserId", SqlDbType.Int).Value = pid;
                await pCmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();

            var dto = new ConversationItemDto
            {
                ConversationId = convId,
                ConversationType = convType,
                Title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim(),
                CreatedByUserId = creatorId.Value,
                CreatedAt = createdAt,
                JoinedAt = createdAt,
                ParticipantCount = participants.Count
            };

            return StatusCode(StatusCodes.Status201Created, new
            {
                success = true,
                message = "Conversation created successfully.",
                data = dto,
                errors = Array.Empty<string>()
            });
        }
        catch (SqlException ex)
        {
            await tx.RollbackAsync();
            return BadRequest(new
            {
                success = false,
                message = "Failed to create conversation.",
                data = (object?)null,
                errors = new[] { ex.Message }
            });
        }
    }

    [HttpGet("conversations/{id:int}/messages")]
    public async Task<IActionResult> GetMessages(int id, [FromQuery] int? userId = null, [FromQuery] int limit = 50)
    {
        var currentUserId = ResolveUserId(userId);
        if (!currentUserId.HasValue || currentUserId.Value <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "User identifier is required.",
                data = (object?)null,
                errors = new[] { "Provide a valid Bearer token, ?userId=<id>, or X-User-Id header." }
            });
        }

        if (limit <= 0 || limit > 200) limit = 50;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var membership = await CheckMembershipAsync(conn, id, currentUserId.Value);
        if (membership == MembershipState.NotFound)
        {
            return NotFound(new
            {
                success = false,
                message = $"Conversation {id} was not found.",
                data = (object?)null,
                errors = new[] { "Conversation does not exist." }
            });
        }

        if (membership == MembershipState.Forbidden)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                message = "Access denied.",
                data = (object?)null,
                errors = new[] { $"User {currentUserId.Value} is not a participant in conversation {id}." }
            });
        }

        var messages = new List<MessageItemDto>();

        const string sql = @"
            SELECT TOP (@Limit)
                m.MessageId,
                m.ConversationId,
                m.SenderId,
                u.FullName AS SenderName,
                m.Content,
                m.SentAt,
                ISNULL(m.IsFlagged, CAST(0 AS BIT)) AS IsFlagged,
                m.FlagReason,
                ISNULL(m.ModerationStatus, N'Clean') AS ModerationStatus
            FROM dbo.Messages m
            LEFT JOIN dbo.Users u ON m.SenderId = u.UserId
            WHERE m.ConversationId = @ConvId
            ORDER BY m.SentAt ASC, m.MessageId ASC;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Limit", SqlDbType.Int).Value = limit;
        cmd.Parameters.Add("@ConvId", SqlDbType.Int).Value = id;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            messages.Add(new MessageItemDto
            {
                MessageId = reader.GetInt32(0),
                ConversationId = reader.GetInt32(1),
                SenderId = reader.GetInt32(2),
                SenderName = reader.IsDBNull(3) ? null : reader.GetString(3),
                Content = reader.GetString(4),
                SentAt = reader.GetDateTime(5),
                IsFlagged = reader.GetBoolean(6),
                FlagReason = reader.IsDBNull(7) ? null : reader.GetString(7),
                ModerationStatus = reader.GetString(8)
            });
        }

        return Ok(new
        {
            success = true,
            message = "Messages retrieved successfully.",
            data = messages,
            errors = Array.Empty<string>()
        });
    }

    [HttpPost("messages")]
    public async Task<IActionResult> SendMessage([FromBody] SendChatMessageDto request, CancellationToken cancellationToken)
    {
        var senderId = ResolveUserId(request.SenderId);
        if (!senderId.HasValue || senderId.Value <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "Sender identifier is required.",
                data = (object?)null,
                errors = new[] { "Provide a valid Bearer token, senderId in body, or X-User-Id header." }
            });
        }

        if (request.ConversationId <= 0)
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid conversation ID.",
                data = (object?)null,
                errors = new[] { "ConversationId must be greater than 0." }
            });
        }

        if (string.IsNullOrWhiteSpace(request.Content))
        {
            return BadRequest(new
            {
                success = false,
                message = "Message content cannot be empty.",
                data = (object?)null,
                errors = new[] { "Content is required." }
            });
        }

        var content = request.Content.Trim();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        var membership = await CheckMembershipAsync(conn, request.ConversationId, senderId.Value);
        if (membership == MembershipState.NotFound)
        {
            return NotFound(new
            {
                success = false,
                message = $"Conversation {request.ConversationId} was not found.",
                data = (object?)null,
                errors = new[] { "Conversation does not exist." }
            });
        }

        if (membership == MembershipState.Forbidden)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                message = "Access denied.",
                data = (object?)null,
                errors = new[] { $"User {senderId.Value} is not a participant in conversation {request.ConversationId}." }
            });
        }

        // Hook ML moderation before persisting message
        var mod = await _analyticsService.ModerateMessageAsync(content, cancellationToken);
        var flagged = !mod.IsAppropriate || mod.IsSpam;
        var modStatus = flagged
            ? (mod.Confidence >= 0.85 ? "Blocked" : "Flagged")
            : "Clean";
        var flagReason = flagged
            ? (string.IsNullOrWhiteSpace(mod.FlagReason)
                ? (mod.IsSpam ? "Flagged as spam by moderation service." : "Flagged as inappropriate by moderation service.")
                : mod.FlagReason)
            : null;

        const string insertMsg = @"
            INSERT INTO dbo.Messages ([ConversationId], [SenderId], [Content], [IsFlagged], [FlagReason], [ModerationStatus])
            OUTPUT INSERTED.MessageId, INSERTED.SentAt
            VALUES (@ConvId, @SenderId, @Content, @IsFlagged, @FlagReason, @ModStatus);";

        int messageId;
        DateTime sentAt;

        await using (var cmd = new SqlCommand(insertMsg, conn))
        {
            cmd.Parameters.Add("@ConvId", SqlDbType.Int).Value = request.ConversationId;
            cmd.Parameters.Add("@SenderId", SqlDbType.Int).Value = senderId.Value;
            cmd.Parameters.Add("@Content", SqlDbType.NVarChar).Value = content;
            cmd.Parameters.Add("@IsFlagged", SqlDbType.Bit).Value = flagged;
            cmd.Parameters.Add("@FlagReason", SqlDbType.NVarChar, 250).Value = (object?)flagReason ?? DBNull.Value;
            cmd.Parameters.Add("@ModStatus", SqlDbType.NVarChar, 30).Value = modStatus;

            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            messageId = r.GetInt32(0);
            sentAt = r.GetDateTime(1);
        }

        string? warningMessage = null;
        if (flagged)
        {
            warningMessage = $"Warning: Your message was flagged ({mod.ClassificationLabel}) and logged for review.";
            await TryInsertModerationLogAsync(
                conn,
                messageId,
                senderId.Value,
                mod.ClassificationLabel,
                mod.Confidence,
                modStatus == "Blocked" ? "MessageBlocked" : "WarningSent",
                flagReason ?? "Flagged by moderation pipeline.",
                cancellationToken);
        }

        var dto = new MessageItemDto
        {
            MessageId = messageId,
            ConversationId = request.ConversationId,
            SenderId = senderId.Value,
            Content = content,
            SentAt = sentAt,
            IsFlagged = flagged,
            FlagReason = flagReason,
            ModerationStatus = modStatus,
            WarningIssued = flagged,
            WarningMessage = warningMessage
        };

        return StatusCode(StatusCodes.Status201Created, new
        {
            success = true,
            message = flagged ? "Message sent with moderation warning." : "Message sent successfully.",
            data = dto,
            errors = Array.Empty<string>()
        });
    }

    private static async Task TryInsertModerationLogAsync(
        SqlConnection conn,
        int messageId,
        int userId,
        string label,
        double confidence,
        string actionTaken,
        string details,
        CancellationToken cancellationToken)
    {
        try
        {
            const string sql = @"
                IF OBJECT_ID(N'dbo.ModerationLogs', N'U') IS NOT NULL
                BEGIN
                    INSERT INTO dbo.ModerationLogs
                        ([MessageId], [UserId], [ClassificationLabel], [ConfidenceScore], [ActionTaken], [LogDetails])
                    VALUES
                        (@MessageId, @UserId, @Label, @Confidence, @ActionTaken, @Details);
                END;";

            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@MessageId", SqlDbType.Int).Value = messageId;
            cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            cmd.Parameters.Add("@Label", SqlDbType.NVarChar, 50).Value =
                string.IsNullOrWhiteSpace(label) ? "Flagged" : label;
            cmd.Parameters.Add("@Confidence", SqlDbType.Float).Value = Math.Clamp(confidence, 0.0, 1.0);
            cmd.Parameters.Add("@ActionTaken", SqlDbType.NVarChar, 50).Value = actionTaken;
            cmd.Parameters.Add("@Details", SqlDbType.NVarChar).Value = details;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException)
        {
            // Keep message flow resilient if ModerationLogs schema differs slightly
        }
    }

    private static async Task<MembershipState> CheckMembershipAsync(SqlConnection conn, int conversationId, int userId)
    {
        const string sql = @"
            SELECT
                CASE WHEN EXISTS (SELECT 1 FROM dbo.Conversations WHERE ConversationId = @ConvId) THEN 1 ELSE 0 END,
                CASE WHEN EXISTS (SELECT 1 FROM dbo.ConversationParticipants WHERE ConversationId = @ConvId AND UserId = @UserId) THEN 1 ELSE 0 END;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@ConvId", SqlDbType.Int).Value = conversationId;
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return MembershipState.NotFound;

        if (r.GetInt32(0) == 0) return MembershipState.NotFound;
        if (r.GetInt32(1) == 0) return MembershipState.Forbidden;
        return MembershipState.Allowed;
    }

    private int? ResolveUserId(int? explicitId)
    {
        var claimVal = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("userId");
        if (int.TryParse(claimVal, out var fromClaim) && fromClaim > 0) return fromClaim;

        if (Request.Headers.TryGetValue("X-User-Id", out var hVal) &&
            int.TryParse(hVal.FirstOrDefault(), out var fromHeader) && fromHeader > 0) return fromHeader;

        if (explicitId.HasValue && explicitId.Value > 0) return explicitId.Value;
        return null;
    }

    private enum MembershipState { NotFound, Forbidden, Allowed }
}