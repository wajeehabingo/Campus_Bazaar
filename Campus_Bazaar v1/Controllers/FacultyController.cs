using System.Data;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class FacultyController : ControllerBase
{
    private readonly string _connectionString;

    public FacultyController(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? configuration.GetConnectionString("CampusBazaarDb")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=CampusBazaarDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }

    [HttpGet]
    public async Task<IActionResult> GetFaculty(
        [FromQuery] string? department = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] string? availability = null,
        [FromQuery] string? q = null)
    {
        var list = new List<FacultyProfileDto>();

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            SELECT
                m.MentorId,
                m.UserId,
                m.FullName,
                m.Email,
                m.Designation,
                m.Specialization,
                m.OfficeHours,
                m.AvailabilityStatus,
                m.Preferences,
                m.IsActive,
                d.DepartmentId,
                d.DepartmentCode,
                d.DepartmentName
            FROM dbo.Mentors m
            INNER JOIN dbo.Departments d ON m.DepartmentId = d.DepartmentId
            WHERE m.IsActive = 1
              AND (@DepartmentId IS NULL OR m.DepartmentId = @DepartmentId)
              AND (
                  @Department IS NULL
                  OR LTRIM(RTRIM(@Department)) = N''
                  OR UPPER(LTRIM(RTRIM(@Department))) = N'ALL'
                  OR UPPER(d.DepartmentCode) = UPPER(LTRIM(RTRIM(@Department)))
              )
              AND (
                  @Availability IS NULL
                  OR LTRIM(RTRIM(@Availability)) = N''
                  OR UPPER(m.AvailabilityStatus) = UPPER(LTRIM(RTRIM(@Availability)))
              )
              AND (
                  @Query IS NULL
                  OR LTRIM(RTRIM(@Query)) = N''
                  OR m.FullName LIKE N'%' + @Query + N'%'
                  OR ISNULL(m.Specialization, N'') LIKE N'%' + @Query + N'%'
                  OR ISNULL(m.Designation, N'') LIKE N'%' + @Query + N'%'
                  OR d.DepartmentCode LIKE N'%' + @Query + N'%'
                  OR d.DepartmentName LIKE N'%' + @Query + N'%'
              )
            ORDER BY d.DepartmentCode, m.FullName;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = (object?)departmentId ?? DBNull.Value;
        cmd.Parameters.Add("@Department", SqlDbType.NVarChar, 20).Value = (object?)department ?? DBNull.Value;
        cmd.Parameters.Add("@Availability", SqlDbType.NVarChar, 30).Value = (object?)availability ?? DBNull.Value;
        cmd.Parameters.Add("@Query", SqlDbType.NVarChar, 200).Value = (object?)q ?? DBNull.Value;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(MapFacultyRow(reader));
        }

        return Ok(new FacultyDirectoryResponseDto
        {
            Success = true,
            Faculty = list,
            Mentors = list
        });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetFacultyById(int id)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"
            SELECT
                m.MentorId,
                m.UserId,
                m.FullName,
                m.Email,
                m.Designation,
                m.Specialization,
                m.OfficeHours,
                m.AvailabilityStatus,
                m.Preferences,
                m.IsActive,
                d.DepartmentId,
                d.DepartmentCode,
                d.DepartmentName
            FROM dbo.Mentors m
            INNER JOIN dbo.Departments d ON m.DepartmentId = d.DepartmentId
            WHERE m.MentorId = @MentorId;";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@MentorId", SqlDbType.Int).Value = id;

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return NotFound(new { success = false, message = $"Faculty mentor with ID {id} was not found." });
        }

        return Ok(MapFacultyRow(reader));
    }

    private static FacultyProfileDto MapFacultyRow(SqlDataReader reader)
    {
        var fullName = reader.GetString(reader.GetOrdinal("FullName"));
        var designation = reader.IsDBNull(reader.GetOrdinal("Designation"))
            ? "Faculty Mentor"
            : reader.GetString(reader.GetOrdinal("Designation"));
        var deptCode = reader.GetString(reader.GetOrdinal("DepartmentCode"));
        var deptName = reader.GetString(reader.GetOrdinal("DepartmentName"));
        var specialization = reader.IsDBNull(reader.GetOrdinal("Specialization"))
            ? "Academic Mentorship & Guidance"
            : reader.GetString(reader.GetOrdinal("Specialization"));
        var officeHours = reader.IsDBNull(reader.GetOrdinal("OfficeHours"))
            ? "By Appointment"
            : reader.GetString(reader.GetOrdinal("OfficeHours"));
        var availability = reader.GetString(reader.GetOrdinal("AvailabilityStatus"));

        var bio = $"{designation} in {deptName} ({deptCode}). Office hours: {officeHours}. Status: {availability}.";

        return new FacultyProfileDto
        {
            MentorId = reader.GetInt32(reader.GetOrdinal("MentorId")),
            UserId = reader.IsDBNull(reader.GetOrdinal("UserId")) ? null : reader.GetInt32(reader.GetOrdinal("UserId")),
            Name = fullName,
            Email = reader.GetString(reader.GetOrdinal("Email")),
            Designation = designation,
            DepartmentId = reader.GetInt32(reader.GetOrdinal("DepartmentId")),
            Department = deptCode,
            DeptFull = deptName,
            Avatar = "assets/male m.jpg",
            Bio = bio,
            Specialization = specialization,
            OfficeHours = officeHours,
            AvailabilityStatus = availability,
            Preferences = reader.IsDBNull(reader.GetOrdinal("Preferences")) ? null : reader.GetString(reader.GetOrdinal("Preferences")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }
}