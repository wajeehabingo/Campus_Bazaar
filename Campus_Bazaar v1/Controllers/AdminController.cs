using System.Data;
using System.Security.Claims;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
public class AdminController : ControllerBase
{
    private readonly string _connectionString;
    private readonly JwtTokenService _jwtTokenService;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public AdminController(IConfiguration configuration, JwtTokenService jwtTokenService)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? throw new InvalidOperationException("Database connection string is not configured.");
        _jwtTokenService = jwtTokenService;
    }

    [HttpPost("api/admin/login")]
    [AllowAnonymous]
    public async Task<IActionResult> AdminLogin([FromBody] AdminLoginRequestDto request)
    {
        var adminId = request.AdminId?.Trim();
        if (string.IsNullOrWhiteSpace(adminId) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new
            {
                success = false,
                message = "Admin ID and password are required.",
                data = (object?)null,
                errors = new[] { "Provide both adminId and password." }
            });
        }

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            SELECT TOP 1 UserId, FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus, CreatedAt
            FROM dbo.Users
            WHERE ([Role] = N'Admin')
              AND (UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(LTRIM(RTRIM(@AdminId)))
                   OR UPPER(LTRIM(RTRIM(Email))) = UPPER(LTRIM(RTRIM(@AdminId))))
            ORDER BY UserId;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@AdminId", SqlDbType.NVarChar, 150).Value = adminId;
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return Unauthorized(new
            {
                success = false,
                message = "Invalid Admin ID or password.",
                data = (object?)null,
                errors = new[] { "Access denied." }
            });
        }

        var user = new User
        {
            UserId = reader.GetInt32(0),
            FullName = reader.GetString(1),
            RegistrationNumber = reader.GetString(2),
            Email = reader.GetString(3),
            PasswordHash = reader.GetString(4),
            Role = reader.GetString(5),
            DepartmentId = reader.GetInt32(6),
            AccountStatus = reader.GetString(7),
            CreatedAt = reader.GetDateTime(8)
        };

        if (!string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                message = "Admin account is not active.",
                data = (object?)null,
                errors = new[] { "Access denied." }
            });
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Invalid Admin ID or password.",
                data = (object?)null,
                errors = new[] { "Access denied." }
            });
        }

        var (token, _) = _jwtTokenService.GenerateToken(user);
        return Ok(new
        {
            success = true,
            message = "Admin login successful.",
            data = new
            {
                token,
                adminId = user.RegistrationNumber,
                name = user.FullName,
                role = user.Role
            },
            errors = Array.Empty<string>()
        });
    }

    [HttpPost("api/resources/{id:int}/report")]
    [Authorize]
    public async Task<IActionResult> ReportResource(int id, [FromBody] ReportResourceRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(new
            {
                success = false,
                message = "Report reason is required.",
                data = (object?)null,
                errors = new[] { "Provide a non-empty reason." }
            });
        }

        var authenticatedUserId = GetAuthenticatedUserId();
        if (!authenticatedUserId.HasValue)
        {
            return Unauthorized(new
            {
                success = false,
                message = "Valid authentication token is required.",
                data = (object?)null,
                errors = new[] { "Missing or invalid user identity claim." }
            });
        }

        var reporterId = authenticatedUserId.Value;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT COUNT(1) FROM dbo.Resources WHERE ResourceId = @Id;";
        await using (var chk = new SqlCommand(existsSql, conn))
        {
            chk.Parameters.Add("@Id", SqlDbType.Int).Value = id;
            var exists = Convert.ToInt32(await chk.ExecuteScalarAsync() ?? 0) > 0;
            if (!exists)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Resource {id} was not found.",
                    data = (object?)null,
                    errors = new[] { "Resource does not exist." }
                });
            }
        }

        const string tableExistsSql = "SELECT OBJECT_ID(N'dbo.ResourceReports', N'U');";
        await using (var tableCheck = new SqlCommand(tableExistsSql, conn))
        {
            var tableExists = await tableCheck.ExecuteScalarAsync();
            if (tableExists == null || tableExists == DBNull.Value)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    success = false,
                    message = "Reporting is not configured in the database yet.",
                    data = (object?)null,
                    errors = new[] { "Apply Database/Scripts/10_ReportingAndAdminAudit.sql before submitting reports." }
                });
            }
        }

        const string insertSql = @"
            INSERT INTO dbo.ResourceReports ([ResourceId], [ReporterId], [Reason], [Status])
            OUTPUT INSERTED.ReportId
            VALUES (@ResourceId, @ReporterId, @Reason, N'Pending');";

        await using var cmd = new SqlCommand(insertSql, conn);
        cmd.Parameters.Add("@ResourceId", SqlDbType.Int).Value = id;
        cmd.Parameters.Add("@ReporterId", SqlDbType.Int).Value = reporterId;
        cmd.Parameters.Add("@Reason", SqlDbType.NVarChar, 500).Value =
            string.IsNullOrWhiteSpace(request.Details)
                ? request.Reason.Trim()
                : $"{request.Reason.Trim()}: {request.Details.Trim()}";

        var reportId = Convert.ToInt32(await cmd.ExecuteScalarAsync());

        return StatusCode(StatusCodes.Status201Created, new
        {
            success = true,
            message = "Resource report submitted successfully.",
            data = new
            {
                reportId,
                resourceId = id,
                reporterId,
                reason = request.Reason.Trim(),
                status = "Pending"
            },
            errors = Array.Empty<string>()
        });
    }

    [HttpGet("api/admin/users")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        if (!await HasVerifiedActiveAdminAsync(cancellationToken))
            return ForbidAdmin();

        var users = new List<object>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            SELECT
                u.UserId,
                u.FullName,
                u.RegistrationNumber,
                u.Email,
                u.Role,
                u.AccountStatus,
                u.CreatedAt,
                d.DepartmentCode,
                d.DepartmentName
            FROM dbo.Users u
            LEFT JOIN dbo.Departments d ON u.DepartmentId = d.DepartmentId
            ORDER BY u.UserId DESC;";

        await using var cmd = new SqlCommand(sql, conn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            users.Add(new
            {
                userId = r.GetInt32(0),
                fullName = r.GetString(1),
                registrationNumber = r.GetString(2),
                email = r.GetString(3),
                role = r.GetString(4),
                accountStatus = r.GetString(5),
                createdAt = r.GetDateTime(6),
                departmentCode = r.IsDBNull(7) ? null : DepartmentCodeHelper.NormalizeCode(r.GetString(7)),
                departmentName = r.IsDBNull(8) ? null : r.GetString(8)
            });
        }

        return Ok(new
        {
            success = true,
            message = "Users retrieved successfully.",
            data = users,
            errors = Array.Empty<string>()
        });
    }

    [HttpPatch("api/admin/users/{id:int}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateUserStatus(int id, [FromBody] UpdateUserStatusDto request, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest(new { success = false, message = "A valid user ID is required." });
        if (!await HasVerifiedActiveAdminAsync(cancellationToken))
            return ForbidAdmin();

        var normalizedStatus = string.Equals(request.AccountStatus, "Suspended", StringComparison.OrdinalIgnoreCase)
            ? "Suspended"
            : string.Equals(request.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase)
                ? "Active"
                : null;

        if (normalizedStatus == null)
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid account status.",
                data = (object?)null,
                errors = new[] { "AccountStatus must be 'Active' or 'Suspended'." }
            });
        }

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            UPDATE dbo.Users
            SET AccountStatus = @Status
            WHERE UserId = @UserId;
            SELECT @@ROWCOUNT;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = normalizedStatus;
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = id;

        var rows = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
        if (rows == 0)
        {
            return NotFound(new
            {
                success = false,
                message = $"User {id} was not found.",
                data = (object?)null,
                errors = new[] { "User does not exist." }
            });
        }

        return Ok(new
        {
            success = true,
            message = $"User {id} status updated to {normalizedStatus}.",
            data = new { userId = id, accountStatus = normalizedStatus },
            errors = Array.Empty<string>()
        });
    }

    [HttpGet("api/admin/reports")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetReports(CancellationToken cancellationToken)
    {
        if (!await HasVerifiedActiveAdminAsync(cancellationToken))
            return ForbidAdmin();

        var reports = new List<object>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT OBJECT_ID(N'dbo.ResourceReports', N'U');";
        await using var chk = new SqlCommand(existsSql, conn);
        var obj = await chk.ExecuteScalarAsync(cancellationToken);
        if (obj == null || obj == DBNull.Value)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                success = false,
                message = "Resource reporting is not configured in the database.",
                data = (object?)null,
                errors = new[] { "Apply Database/Scripts/10_ReportingAndAdminAudit.sql, then retry." }
            });
        }

        {
            const string sql = @"
                SELECT TOP 100
                    rr.ReportId,
                    rr.ResourceId,
                    r.Title AS ResourceTitle,
                    c.CourseCode,
                    d.DepartmentCode,
                    r.FileType,
                    r.FileSize,
                    uploader.FullName AS UploaderName,
                    rr.ReporterId,
                    reporter.FullName AS ReporterName,
                    rr.Reason,
                    rr.Status,
                    rr.CreatedAt
                FROM dbo.ResourceReports rr
                LEFT JOIN dbo.Resources r ON rr.ResourceId = r.ResourceId
                LEFT JOIN dbo.Courses c ON r.CourseId = c.CourseId
                LEFT JOIN dbo.Departments d ON c.DepartmentId = d.DepartmentId
                LEFT JOIN dbo.Users reporter ON rr.ReporterId = reporter.UserId
                LEFT JOIN dbo.Users uploader ON r.UploadedByUserId = uploader.UserId
                ORDER BY rr.CreatedAt DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                reports.Add(new
                {
                    reportId = reader.GetInt32(0),
                    resourceId = reader.GetInt32(1),
                    resourceTitle = reader.IsDBNull(2) ? null : reader.GetString(2),
                    courseCode = reader.IsDBNull(3) ? null : reader.GetString(3),
                    department = reader.IsDBNull(4) ? null : DepartmentCodeHelper.NormalizeCode(reader.GetString(4)),
                    fileType = reader.IsDBNull(5) ? null : reader.GetString(5),
                    sizeKb = reader.IsDBNull(6) ? 0 : (long)Math.Ceiling(reader.GetInt64(6) / 1024d),
                    uploader = reader.IsDBNull(7) ? null : reader.GetString(7),
                    reporterId = reader.GetInt32(8),
                    reporterName = reader.IsDBNull(9) ? null : reader.GetString(9),
                    reason = reader.GetString(10),
                    status = reader.GetString(11),
                    createdAt = reader.GetDateTime(12)
                });
            }
        }

        return Ok(new
        {
            success = true,
            message = "Reports retrieved successfully.",
            data = reports,
            errors = Array.Empty<string>()
        });
    }

    [HttpPatch("api/admin/reports/{id:int}/resolve")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ResolveReport(int id, [FromBody] ResolveReportDto request, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest(new { success = false, message = "A valid report ID is required." });
        if (!await HasVerifiedActiveAdminAsync(cancellationToken))
            return ForbidAdmin();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT OBJECT_ID(N'dbo.ResourceReports', N'U');";
        await using var chk = new SqlCommand(existsSql, conn);
        var obj = await chk.ExecuteScalarAsync();
        if (obj == null || obj == DBNull.Value)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                success = false,
                message = "Resource reporting is not configured in the database.",
                data = (object?)null,
                errors = new[] { "Apply Database/Scripts/10_ReportingAndAdminAudit.sql, then retry." }
            });
        }

        int? resourceId = null;
        const string getSql = "SELECT ResourceId FROM dbo.ResourceReports WHERE ReportId = @ReportId;";
        await using (var gCmd = new SqlCommand(getSql, conn))
        {
            gCmd.Parameters.Add("@ReportId", SqlDbType.Int).Value = id;
            var resObj = await gCmd.ExecuteScalarAsync();
            if (resObj == null || resObj == DBNull.Value)
            {
                return NotFound(new
                {
                    success = false,
                    message = $"Report {id} was not found.",
                    data = (object?)null,
                    errors = new[] { "Report does not exist." }
                });
            }
            resourceId = Convert.ToInt32(resObj);
        }

        var statusValue = string.IsNullOrWhiteSpace(request.Resolution) ? "Resolved" : request.Resolution.Trim();
        if (!string.Equals(statusValue, "Resolved", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(statusValue, "Dismissed", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid report resolution.",
                data = (object?)null,
                errors = new[] { "Resolution must be 'Resolved' or 'Dismissed'." }
            });
        }
        statusValue = string.Equals(statusValue, "Dismissed", StringComparison.OrdinalIgnoreCase) ? "Dismissed" : "Resolved";

        var adminUserId = GetAuthenticatedUserId();
        var resolutionNotes = string.IsNullOrWhiteSpace(request.AdminNotes)
            ? null
            : request.AdminNotes.Trim();
        if (resolutionNotes?.Length > 500)
        {
            resolutionNotes = resolutionNotes[..500];
        }

        await using var transaction = await conn.BeginTransactionAsync(cancellationToken);
        try
        {
            const string updSql = @"
                UPDATE dbo.ResourceReports
                SET Status = @Status,
                    ReviewedByAdminId = @ReviewedByAdminId,
                    ResolutionNotes = @ResolutionNotes,
                    ResolvedAt = SYSUTCDATETIME()
                WHERE ReportId = @ReportId;";
            await using (var uCmd = new SqlCommand(updSql, conn, (SqlTransaction)transaction))
            {
                uCmd.Parameters.Add("@Status", SqlDbType.NVarChar, 30).Value = statusValue;
                uCmd.Parameters.Add("@ReviewedByAdminId", SqlDbType.Int).Value = (object?)adminUserId ?? DBNull.Value;
                uCmd.Parameters.Add("@ResolutionNotes", SqlDbType.NVarChar, 500).Value = (object?)resolutionNotes ?? DBNull.Value;
                uCmd.Parameters.Add("@ReportId", SqlDbType.Int).Value = id;
                await uCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            if (request.RemoveResource && resourceId.HasValue)
            {
                const string flagResSql = @"
                    UPDATE dbo.Resources
                    SET Status = N'Flagged'
                    WHERE ResourceId = @ResourceId;";
                await using var rCmd = new SqlCommand(flagResSql, conn, (SqlTransaction)transaction);
                rCmd.Parameters.Add("@ResourceId", SqlDbType.Int).Value = resourceId.Value;
                await rCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return Ok(new
        {
            success = true,
            message = $"Report {id} updated to {statusValue}.",
            data = new { reportId = id, status = statusValue, resourceId, resourceFlagged = request.RemoveResource },
            errors = Array.Empty<string>()
        });
    }

    [HttpGet("api/admin/moderation-logs")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetModerationLogs(CancellationToken cancellationToken)
    {
        if (!await HasVerifiedActiveAdminAsync(cancellationToken))
            return ForbidAdmin();

        var logs = new List<object>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string existsSql = "SELECT OBJECT_ID(N'dbo.ModerationLogs', N'U');";
        await using var chk = new SqlCommand(existsSql, conn);
        var obj = await chk.ExecuteScalarAsync();

        if (obj != null && obj != DBNull.Value)
        {
            const string sql = @"
                SELECT TOP 100
                    ml.LogId,
                    ml.MessageId,
                    ml.UserId,
                    u.FullName AS UserName,
                    ml.ClassificationLabel,
                    ml.ConfidenceScore,
                    ml.ActionTaken,
                    ml.LogDetails,
                    ml.CreatedAt
                FROM dbo.ModerationLogs ml
                LEFT JOIN dbo.Users u ON ml.UserId = u.UserId
                ORDER BY ml.CreatedAt DESC;";

            await using var cmd = new SqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new
                {
                    logId = reader.GetInt32(0),
                    messageId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1),
                    userId = reader.GetInt32(2),
                    userName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    classificationLabel = reader.GetString(4),
                    confidenceScore = reader.GetDouble(5),
                    actionTaken = reader.GetString(6),
                    logDetails = reader.IsDBNull(7) ? null : reader.GetString(7),
                    createdAt = reader.GetDateTime(8)
                });
            }
        }

        return Ok(new
        {
            success = true,
            message = "Moderation logs retrieved successfully.",
            data = logs,
            errors = Array.Empty<string>()
        });
    }

    private async Task<bool> HasVerifiedActiveAdminAsync(CancellationToken cancellationToken)
    {
        if (User?.Identity?.IsAuthenticated != true)
            return false;

        var roleClaims = User.FindAll(ClaimTypes.Role)
            .Concat(User.FindAll("role"))
            .Select(claim => claim.Value);
        if (!roleClaims.Any(role => string.Equals(role?.Trim(), "Admin", StringComparison.OrdinalIgnoreCase)))
            return false;

        var adminId = GetAuthenticatedUserId();
        if (!adminId.HasValue)
            return false;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        const string sql = "SELECT COUNT(1) FROM dbo.Users WHERE UserId = @UserId AND [Role] = N'Admin' AND AccountStatus = N'Active';";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = adminId.Value;
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1;
    }

    private int? GetAuthenticatedUserId()
    {
        var candidates = new[]
        {
            User?.FindFirstValue(ClaimTypes.NameIdentifier),
            User?.FindFirstValue("nameid"),
            User?.FindFirstValue("sub")
        };

        foreach (var raw in candidates)
        {
            if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw.Trim(), out var parsedId) && parsedId > 0)
            {
                return parsedId;
            }
        }

        return null;
    }

    private IActionResult ForbidAdmin() =>
        StatusCode(StatusCodes.Status403Forbidden, new
        {
            success = false,
            message = "Admin role required.",
            data = (object?)null,
            errors = new[] { "Only users with Admin role can access this endpoint." }
        });
}
