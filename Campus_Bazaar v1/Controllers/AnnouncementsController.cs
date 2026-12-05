using System.Data;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class AnnouncementsController : ControllerBase
{
    private readonly string _connectionString;

    public AnnouncementsController(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusBazaarDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }

    [HttpGet]
    public async Task<IActionResult> GetAnnouncements(
        [FromQuery] string? department = null,
        [FromQuery] int? departmentId = null)
    {
        var items = new List<AnnouncementItemDto>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        // Only query dbo.Announcements if Member 3 has added the table to CampusBazaarDb
        const string existsSql = "SELECT OBJECT_ID(N'dbo.Announcements', N'U');";
        await using var existsCmd = new SqlCommand(existsSql, conn);
        var tableObj = await existsCmd.ExecuteScalarAsync();

        if (tableObj != null && tableObj != DBNull.Value)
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
                WHERE (@DepartmentId IS NULL OR a.DepartmentId = @DepartmentId)
                  AND (
                      @Department IS NULL
                      OR LTRIM(RTRIM(@Department)) = N''
                      OR UPPER(LTRIM(RTRIM(@Department))) = N'ALL'
                      OR UPPER(ISNULL(d.DepartmentCode, N'ALL')) = UPPER(LTRIM(RTRIM(@Department)))
                  )
                ORDER BY a.CreatedAt DESC;";

            await using var cmd = new SqlCommand(querySql, conn);
            cmd.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = (object?)departmentId ?? DBNull.Value;
            cmd.Parameters.Add("@Department", SqlDbType.NVarChar, 20).Value = (object?)department ?? DBNull.Value;

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var createdAt = reader.IsDBNull(reader.GetOrdinal("CreatedAt"))
                    ? DateTime.UtcNow
                    : reader.GetDateTime(reader.GetOrdinal("CreatedAt"));

                items.Add(new AnnouncementItemDto
                {
                    Id = reader.GetInt32(reader.GetOrdinal("AnnouncementId")),
                    Title = reader.GetString(reader.GetOrdinal("Title")),
                    Body = reader.GetString(reader.GetOrdinal("Body")),
                    Department = reader.GetString(reader.GetOrdinal("DepartmentCode")),
                    Date = createdAt.ToString("MMMM dd, yyyy")
                });
            }
        }

        return Ok(new AnnouncementsResponseDto
        {
            Success = true,
            Announcements = items
        });
    }
}