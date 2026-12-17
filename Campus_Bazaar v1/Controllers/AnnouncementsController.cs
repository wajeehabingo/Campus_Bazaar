using System.Data;
using System.Globalization;
using System.Security.Claims;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnnouncementsController : ControllerBase
{
    private readonly string _connectionString;
    private readonly ILogger<AnnouncementsController> _logger;

    public AnnouncementsController(IConfiguration configuration, ILogger<AnnouncementsController> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Database connection string 'DefaultConnection' is not configured.");
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAnnouncements(
        [FromQuery] string? department = null,
        [FromQuery] int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        if (departmentId is <= 0)
            return BadRequest(new { success = false, message = "Department ID must be a positive number." });
        if (department?.Length > 10)
            return BadRequest(new { success = false, message = "Department code cannot exceed 10 characters." });

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(cancellationToken);
            if (!await HasAnnouncementTableAsync(conn, cancellationToken))
                return SchemaUnavailable();

            var normalizedDepartment = department?.Trim();
            if (!string.IsNullOrEmpty(normalizedDepartment) && !normalizedDepartment.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                const string departmentSql = "SELECT DepartmentId FROM dbo.Departments WHERE UPPER(DepartmentCode) = @DepartmentCode;";
                await using var departmentCmd = new SqlCommand(departmentSql, conn);
                departmentCmd.Parameters.Add("@DepartmentCode", SqlDbType.NVarChar, 10).Value = normalizedDepartment.ToUpperInvariant();
                var foundId = await departmentCmd.ExecuteScalarAsync(cancellationToken);
                if (foundId is null or DBNull)
                    return BadRequest(new { success = false, message = "The selected department does not exist." });
                if (departmentId.HasValue && departmentId.Value != Convert.ToInt32(foundId, CultureInfo.InvariantCulture))
                    return BadRequest(new { success = false, message = "Department code and department ID do not match." });
                departmentId = Convert.ToInt32(foundId, CultureInfo.InvariantCulture);
            }
            else if (departmentId.HasValue)
            {
                const string departmentSql = "SELECT DepartmentCode FROM dbo.Departments WHERE DepartmentId = @DepartmentId;";
                await using var departmentCmd = new SqlCommand(departmentSql, conn);
                departmentCmd.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = departmentId.Value;
                var foundCode = await departmentCmd.ExecuteScalarAsync(cancellationToken);
                if (foundCode is null or DBNull)
                    return BadRequest(new { success = false, message = "The selected department does not exist." });
            }
            else
            {
                departmentId = null;
            }

            var items = await ReadAnnouncementsAsync(conn, departmentId, cancellationToken);
            return Ok(new AnnouncementsResponseDto { Announcements = items });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Announcement listing failed due to a database error.");
            return DatabaseUnavailable();
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("/api/admin/announcements")]
    public async Task<IActionResult> GetAdminAnnouncements(CancellationToken cancellationToken)
    {
        var adminId = GetAuthenticatedUserId();
        if (!adminId.HasValue)
            return ForbidAdmin();

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(cancellationToken);
            if (!await HasAnnouncementTableAsync(conn, cancellationToken))
                return SchemaUnavailable();
            if (!await IsActiveAdminAsync(conn, adminId.Value, cancellationToken))
                return ForbidAdmin();

            var items = await ReadAnnouncementsAsync(conn, departmentId: null, cancellationToken);
            return Ok(new AnnouncementsResponseDto { Announcements = items });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Admin announcement listing failed due to a database error.");
            return DatabaseUnavailable();
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("/api/admin/announcements")]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> CreateAnnouncement(
        [FromBody] CreateAnnouncementRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Title) ||
            string.IsNullOrWhiteSpace(request.Body) || string.IsNullOrWhiteSpace(request.Department))
        {
            return BadRequest(new { success = false, message = "Title, message, and department are required." });
        }

        var title = request.Title.Trim();
        var body = request.Body.Trim();
        var departmentCode = request.Department.Trim().ToUpperInvariant();
        if (title.Length == 0 || body.Length == 0)
        {
            return BadRequest(new { success = false, message = "Title and message cannot be blank." });
        }

        var adminId = GetAuthenticatedUserId();
        if (!adminId.HasValue)
            return ForbidAdmin();

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(cancellationToken);
            if (!await HasAnnouncementTableAsync(conn, cancellationToken))
                return SchemaUnavailable();
            if (!await IsActiveAdminAsync(conn, adminId.Value, cancellationToken))
                return ForbidAdmin();

            int? departmentId = null;
            if (departmentCode != "ALL")
            {
                const string departmentSql = "SELECT DepartmentId FROM dbo.Departments WHERE UPPER(DepartmentCode) = @DepartmentCode;";
                await using var departmentCmd = new SqlCommand(departmentSql, conn);
                departmentCmd.Parameters.Add("@DepartmentCode", SqlDbType.NVarChar, 10).Value = departmentCode;
                var departmentResult = await departmentCmd.ExecuteScalarAsync(cancellationToken);
                if (departmentResult == null || departmentResult == DBNull.Value)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "The selected department does not exist.",
                        errors = new[] { "Choose ALL, DS, SE, BDA, or APC." }
                    });
                }
                departmentId = Convert.ToInt32(departmentResult, CultureInfo.InvariantCulture);
            }

            const string insertSql = @"
                INSERT INTO dbo.Announcements (Title, Body, DepartmentId, PostedByUserId)
                OUTPUT INSERTED.AnnouncementId, INSERTED.CreatedAt
                VALUES (@Title, @Body, @DepartmentId, @PostedByUserId);";
            await using var insertCmd = new SqlCommand(insertSql, conn);
            insertCmd.Parameters.Add("@Title", SqlDbType.NVarChar, 200).Value = title;
            insertCmd.Parameters.Add("@Body", SqlDbType.NVarChar, 4000).Value = body;
            insertCmd.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = (object?)departmentId ?? DBNull.Value;
            insertCmd.Parameters.Add("@PostedByUserId", SqlDbType.Int).Value = adminId.Value;
            await using var reader = await insertCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidOperationException("Announcement insert did not return its created row.");

            var created = new AnnouncementItemDto
            {
                Id = reader.GetInt32(0),
                Title = title,
                Body = body,
                Department = departmentCode,
                Date = reader.GetDateTime(1).ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture)
            };
            return StatusCode(StatusCodes.Status201Created, new
            {
                success = true,
                message = "Announcement published successfully.",
                data = created,
                errors = Array.Empty<string>()
            });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Announcement creation failed due to a database error.");
            return DatabaseUnavailable();
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("/api/admin/announcements/{id:int}")]
    public async Task<IActionResult> DeleteAnnouncement(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest(new { success = false, message = "A valid announcement ID is required." });
        var adminId = GetAuthenticatedUserId();
        if (!adminId.HasValue)
            return ForbidAdmin();

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(cancellationToken);
            if (!await HasAnnouncementTableAsync(conn, cancellationToken))
                return SchemaUnavailable();
            if (!await IsActiveAdminAsync(conn, adminId.Value, cancellationToken))
                return ForbidAdmin();

            const string sql = "DELETE FROM dbo.Announcements WHERE AnnouncementId = @AnnouncementId;";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@AnnouncementId", SqlDbType.Int).Value = id;
            if (await cmd.ExecuteNonQueryAsync(cancellationToken) == 0)
                return NotFound(new { success = false, message = "Announcement was not found." });

            return Ok(new { success = true, message = "Announcement deleted successfully." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Announcement deletion failed due to a database error.");
            return DatabaseUnavailable();
        }
    }

    private static async Task<List<AnnouncementItemDto>> ReadAnnouncementsAsync(
        SqlConnection connection,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        const string querySql = @"
            SELECT TOP 50
                a.AnnouncementId,
                a.Title,
                a.Body,
                a.CreatedAt,
                ISNULL(d.DepartmentCode, N'ALL') AS DepartmentCode
            FROM dbo.Announcements a
            LEFT JOIN dbo.Departments d ON a.DepartmentId = d.DepartmentId
            WHERE (@DepartmentId IS NULL OR a.DepartmentId = @DepartmentId OR a.DepartmentId IS NULL)
            ORDER BY a.CreatedAt DESC, a.AnnouncementId DESC;";

        var items = new List<AnnouncementItemDto>();
        await using var command = new SqlCommand(querySql, connection);
        command.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = (object?)departmentId ?? DBNull.Value;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new AnnouncementItemDto
            {
                Id = reader.GetInt32(reader.GetOrdinal("AnnouncementId")),
                Title = reader.GetString(reader.GetOrdinal("Title")),
                Body = reader.GetString(reader.GetOrdinal("Body")),
                Department = reader.GetString(reader.GetOrdinal("DepartmentCode")),
                Date = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                    .ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture)
            });
        }

        return items;
    }

    private static async Task<bool> HasAnnouncementTableAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("SELECT OBJECT_ID(N'dbo.Announcements', N'U');", connection);
        return await command.ExecuteScalarAsync(cancellationToken) is not null and not DBNull;
    }

    private static async Task<bool> IsActiveAdminAsync(SqlConnection connection, int adminId, CancellationToken cancellationToken)
    {
        const string sql = "SELECT COUNT(1) FROM dbo.Users WHERE UserId = @UserId AND Role = N'Admin' AND AccountStatus = N'Active';";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = adminId;
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) == 1;
    }

    private int? GetAuthenticatedUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("nameid")
            ?? User.FindFirstValue("sub");
        return int.TryParse(userId, out var parsedId) && parsedId > 0 ? parsedId : null;
    }

    private IActionResult SchemaUnavailable() => StatusCode(StatusCodes.Status503ServiceUnavailable, new
    {
        success = false,
        message = "Announcements are not configured in the database.",
        errors = new[] { "Apply Database/Scripts/14_Announcements.sql, then retry." }
    });

    private IActionResult DatabaseUnavailable() => StatusCode(StatusCodes.Status503ServiceUnavailable, new
    {
        success = false,
        message = "Announcements are temporarily unavailable because the database could not complete the request."
    });

    private IActionResult ForbidAdmin() => StatusCode(StatusCodes.Status403Forbidden, new
    {
        success = false,
        message = "An active administrator account is required."
    });
}
