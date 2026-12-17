using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/admin/student-invitations")]
[Authorize(Roles = "Admin")]
public sealed class StudentInvitationsController : ControllerBase
{
    private const int MaxRosterRows = 500;
    private const int MaxFileBytes = 1_048_576;
    private static readonly PasswordHasher<InvitationSubject> CodeHasher = new();
    private readonly string _connectionString;

    public StudentInvitationsController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Database connection string is not configured.");
    }

    [HttpPost("import")]
    [RequestSizeLimit(MaxFileBytes)]
    public async Task<IActionResult> ImportRoster([FromForm] IFormFile? rosterFile, CancellationToken cancellationToken)
    {
        if (!await IsActiveAdminAsync(cancellationToken))
            return StatusCode(StatusCodes.Status403Forbidden, Failure("An active administrator account is required."));
        if (rosterFile == null || rosterFile.Length == 0 || rosterFile.Length > MaxFileBytes)
            return BadRequest(Failure("Upload a non-empty CSV file smaller than 1 MB."));

        List<RosterRow> rows;
        try
        {
            rows = await ParseRosterAsync(rosterFile, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(Failure(exception.Message));
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(Failure("The CSV must be valid UTF-8 text."));
        }

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var programIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in rows.Select(row => row.DepartmentCode).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await using var departmentCommand = new SqlCommand(
                "SELECT DepartmentId FROM dbo.Departments WHERE UPPER(DepartmentCode) = @Code;", connection, transaction);
            departmentCommand.Parameters.Add("@Code", SqlDbType.NVarChar, 10).Value = code;
            var value = await departmentCommand.ExecuteScalarAsync(cancellationToken);
            if (value is null or DBNull)
                return BadRequest(Failure("The roster contains a program code not configured in the database."));
            programIds[code] = Convert.ToInt32(value);
        }

        var invitationCodes = new List<InvitationExportRow>();
        var alreadyRedeemedCount = 0;
        var existingAccountCount = 0;
        foreach (var row in rows)
        {
            (string FullName, int DepartmentId, bool Redeemed)? existing;
            try
            {
                existing = await ReadInvitationAsync(connection, transaction, row.RegistrationNumber, cancellationToken);
            }
            catch (SqlException exception) when (exception.Number == 208)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    Failure("Roster invitations are not configured in the database. Apply Database/Scripts/16_StudentInvitations.sql."));
            }

            if (existing is not null)
            {
                if (!string.Equals(existing.Value.FullName, row.FullName, StringComparison.OrdinalIgnoreCase) ||
                    existing.Value.DepartmentId != programIds[row.DepartmentCode])
                    return Conflict(Failure("An existing roster entry differs from this CSV. No roster changes were saved."));
                if (existing.Value.Redeemed)
                {
                    alreadyRedeemedCount++;
                    continue;
                }
            }

            await using (var userCommand = new SqlCommand(
                @"SELECT TOP 1 DepartmentId, [Role]
                  FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                  WHERE UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@RegistrationNumber);",
                connection, transaction))
            {
                userCommand.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = row.RegistrationNumber;
                await using var userReader = await userCommand.ExecuteReaderAsync(cancellationToken);
                if (await userReader.ReadAsync(cancellationToken))
                {
                    if (userReader.GetInt32(0) != programIds[row.DepartmentCode] ||
                        !string.Equals(userReader.GetString(1), "Student", StringComparison.OrdinalIgnoreCase))
                        return Conflict(Failure("A roster registration number conflicts with an existing account. No roster changes were saved."));
                    existingAccountCount++;
                }
            }

            var code = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            var hash = CodeHasher.HashPassword(new InvitationSubject(), code);
            var expiresAt = DateTime.UtcNow.AddDays(30);
            if (existing is null)
            {
                const string insertSql = @"
                    INSERT INTO dbo.StudentInvitations
                        (RegistrationNumber, FullName, DepartmentId, InvitationCodeHash, ImportedAtUtc, ExpiresAtUtc, RedeemedAtUtc)
                    VALUES (@RegistrationNumber, @FullName, @DepartmentId, @CodeHash, SYSUTCDATETIME(), @ExpiresAtUtc, NULL);";
                await using var insert = new SqlCommand(insertSql, connection, transaction);
                AddRosterParameters(insert, row, programIds[row.DepartmentCode], hash, expiresAt);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                const string updateSql = @"
                    UPDATE dbo.StudentInvitations
                    SET InvitationCodeHash = @CodeHash, ImportedAtUtc = SYSUTCDATETIME(), ExpiresAtUtc = @ExpiresAtUtc
                    WHERE UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@RegistrationNumber) AND RedeemedAtUtc IS NULL;";
                await using var update = new SqlCommand(updateSql, connection, transaction);
                update.Parameters.Add("@CodeHash", SqlDbType.NVarChar, 255).Value = hash;
                update.Parameters.Add("@ExpiresAtUtc", SqlDbType.DateTime2).Value = expiresAt;
                update.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = row.RegistrationNumber;
                if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                    return Conflict(Failure("A roster entry changed while importing. No roster changes were saved."));
            }

            invitationCodes.Add(new InvitationExportRow(row.RegistrationNumber, row.FullName, code));
        }

        await transaction.CommitAsync(cancellationToken);
        return Ok(new
        {
            success = true,
            message = "Roster processed. Download and distribute the one-time codes now; they will not be shown again.",
            data = new { createdOrRotated = invitationCodes.Count, alreadyRedeemed = alreadyRedeemedCount, existingAccounts = existingAccountCount, codes = invitationCodes },
            errors = Array.Empty<string>()
        });
    }

    private async Task<bool> IsActiveAdminAsync(CancellationToken cancellationToken)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("nameid")
            ?? User.FindFirstValue("sub");
        if (!int.TryParse(rawId, out var userId) || userId <= 0)
            return false;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            "SELECT COUNT(1) FROM dbo.Users WHERE UserId = @UserId AND [Role] = N'Admin' AND AccountStatus = N'Active';", connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1;
    }

    private static async Task<List<RosterRow>> ParseRosterAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var rows = new List<RosterRow>();
        var registrationNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var stream = file.OpenReadStream();
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
        var headerLine = await reader.ReadLineAsync(cancellationToken);
        if (headerLine is null)
            throw new InvalidDataException("The CSV is empty.");

        string[] headers;
        try
        {
            headers = ParseCsvLine(headerLine).Select(NormalizeHeader).ToArray();
        }
        catch (FormatException)
        {
            throw new InvalidDataException("The CSV header row has invalid quoting.");
        }
        var registrationIndex = Array.IndexOf(headers, "regno");
        var nameIndex = Array.IndexOf(headers, "names");
        var programIndex = Array.IndexOf(headers, "programcode");
        if (registrationIndex < 0 || nameIndex < 0 || programIndex < 0)
            throw new InvalidDataException("CSV headers must include Reg No, Names, and Program Code.");

        var rowNumber = 1;
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            rowNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;
            if (rows.Count >= MaxRosterRows)
                throw new InvalidDataException($"The CSV may contain no more than {MaxRosterRows} students.");

            string[] fields;
            try
            {
                fields = ParseCsvLine(line);
            }
            catch (FormatException)
            {
                throw new InvalidDataException($"CSV row {rowNumber} has invalid quoting.");
            }
            if (fields.Length <= Math.Max(registrationIndex, Math.Max(nameIndex, programIndex)))
                throw new InvalidDataException($"CSV row {rowNumber} is missing required values.");

            var registrationNumber = fields[registrationIndex].Trim();
            var fullName = fields[nameIndex].Trim();
            var suppliedCode = DepartmentCodeHelper.NormalizeCode(fields[programIndex]);
            if (registrationNumber.Length > 50 || string.IsNullOrWhiteSpace(fullName) || fullName.Length > 150 ||
                !RegistrationNumberHelper.TryGetDepartmentCode(registrationNumber, out var expectedCode) ||
                !string.Equals(suppliedCode, expectedCode, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"CSV row {rowNumber} has an invalid name, registration number, or mismatched program code.");
            if (!registrationNumbers.Add(registrationNumber))
                throw new InvalidDataException($"The CSV contains a duplicate registration number on row {rowNumber}.");

            rows.Add(new RosterRow(registrationNumber, fullName, expectedCode));
        }

        if (rows.Count == 0)
            throw new InvalidDataException("The CSV contains no student rows.");
        return rows;
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var insideQuotes = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (character == '"')
            {
                if (insideQuotes && index + 1 < line.Length && line[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    insideQuotes = !insideQuotes;
                }
            }
            else if (character == ',' && !insideQuotes)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
            {
                field.Append(character);
            }
        }

        if (insideQuotes)
            throw new FormatException("Unclosed quoted field.");
        fields.Add(field.ToString());
        return fields.ToArray();
    }

    private static string NormalizeHeader(string header) =>
        new(header.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static async Task<(string FullName, int DepartmentId, bool Redeemed)?> ReadInvitationAsync(
        SqlConnection connection, SqlTransaction transaction, string registrationNumber, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT FullName, DepartmentId, RedeemedAtUtc
            FROM dbo.StudentInvitations WITH (UPDLOCK, HOLDLOCK)
            WHERE UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@RegistrationNumber);";
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = registrationNumber;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;
        return (reader.GetString(0), reader.GetInt32(1), !reader.IsDBNull(2));
    }

    private static void AddRosterParameters(SqlCommand command, RosterRow row, int departmentId, string hash, DateTime expiresAt)
    {
        command.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = row.RegistrationNumber;
        command.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = row.FullName;
        command.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = departmentId;
        command.Parameters.Add("@CodeHash", SqlDbType.NVarChar, 255).Value = hash;
        command.Parameters.Add("@ExpiresAtUtc", SqlDbType.DateTime2).Value = expiresAt;
    }

    private static object Failure(string message) => new
    {
        success = false,
        message,
        data = (object?)null,
        errors = Array.Empty<string>()
    };

    private sealed record RosterRow(string RegistrationNumber, string FullName, string DepartmentCode);
    private sealed record InvitationExportRow(string RegistrationNumber, string FullName, string InvitationCode);
    private sealed class InvitationSubject { }
}
