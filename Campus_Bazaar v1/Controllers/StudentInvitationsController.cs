using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Campus_Bazaar_v1.Services;
using ClosedXML.Excel;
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
    private const int MaxFileBytes = 5 * 1024 * 1024;
    private static readonly PasswordHasher<InvitationSubject> CodeHasher = new();
    private readonly string _connectionString;
    private readonly ILogger<StudentInvitationsController> _logger;

    public StudentInvitationsController(
        IConfiguration configuration,
        ILogger<StudentInvitationsController> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Database connection string is not configured.");
        _logger = logger;
    }

    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileBytes)]
    public async Task<IActionResult> ImportRoster(
        [FromForm] IFormFile? rosterFile,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveAdminAsync(cancellationToken))
            return StatusCode(StatusCodes.Status403Forbidden, Failure("An active administrator account is required."));

        if (rosterFile is null || rosterFile.Length == 0 || rosterFile.Length > MaxFileBytes)
            return BadRequest(Failure("Upload a non-empty CSV or XLSX file no larger than 5 MB."));

        var extension = Path.GetExtension(rosterFile.FileName);
        if (!extension.Equals(".csv", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(Failure("Only .csv and .xlsx roster files are supported."));

        List<RosterRow> rows;
        try
        {
            rows = extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
                ? ParseExcelRoster(rosterFile)
                : await ParseCsvRosterAsync(rosterFile, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(Failure(exception.Message));
        }
        catch (DecoderFallbackException)
        {
            return BadRequest(Failure("The CSV must be valid UTF-8 text."));
        }
        catch (Exception exception) when (extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) &&
                                          exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Could not read uploaded student roster workbook.");
            return BadRequest(Failure("The XLSX file could not be read. Open it in Excel and save it as a valid .xlsx workbook."));
        }

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

            var departmentIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var code in rows.Select(row => row.DepartmentCode).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                await using var departmentCommand = new SqlCommand(
                    "SELECT DepartmentId FROM dbo.Departments WHERE UPPER(LTRIM(RTRIM(DepartmentCode))) = @Code;",
                    connection, transaction);
                departmentCommand.Parameters.Add("@Code", SqlDbType.NVarChar, 10).Value = code;
                var value = await departmentCommand.ExecuteScalarAsync(cancellationToken);
                if (value is null or DBNull)
                    return BadRequest(Failure($"Program code '{code}' is not configured in dbo.Departments."));
                departmentIds[code] = Convert.ToInt32(value);
            }

            var invitationCodes = new List<InvitationExportRow>();
            var alreadyRedeemedCount = 0;
            var existingAccountCount = 0;

            foreach (var row in rows)
            {
                var departmentId = departmentIds[row.DepartmentCode];
                var existing = await ReadInvitationAsync(
                    connection, transaction, row.RegistrationNumber, cancellationToken);

                if (existing is not null)
                {
                    if (!string.Equals(existing.Value.FullName, row.FullName, StringComparison.OrdinalIgnoreCase) ||
                        existing.Value.DepartmentId != departmentId)
                        return Conflict(Failure(
                            $"Roster entry {row.RegistrationNumber} differs from the existing imported record. No changes were committed."));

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
                        if (userReader.GetInt32(0) != departmentId ||
                            !string.Equals(userReader.GetString(1), "Student", StringComparison.OrdinalIgnoreCase))
                            return Conflict(Failure(
                                $"Registration number {row.RegistrationNumber} conflicts with an existing non-matching account."));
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
                        VALUES
                            (@RegistrationNumber, @FullName, @DepartmentId, @CodeHash, SYSUTCDATETIME(), @ExpiresAtUtc, NULL);";
                    await using var insert = new SqlCommand(insertSql, connection, transaction);
                    AddRosterParameters(insert, row, departmentId, hash, expiresAt);
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }
                else
                {
                    const string updateSql = @"
                        UPDATE dbo.StudentInvitations
                        SET InvitationCodeHash = @CodeHash,
                            ImportedAtUtc = SYSUTCDATETIME(),
                            ExpiresAtUtc = @ExpiresAtUtc
                        WHERE RegistrationNumber = @RegistrationNumber AND RedeemedAtUtc IS NULL;";
                    await using var update = new SqlCommand(updateSql, connection, transaction);
                    update.Parameters.Add("@CodeHash", SqlDbType.NVarChar, 255).Value = hash;
                    update.Parameters.Add("@ExpiresAtUtc", SqlDbType.DateTime2).Value = expiresAt;
                    update.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = row.RegistrationNumber;
                    if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                        return Conflict(Failure("A roster entry changed during import. No changes were committed."));
                }

                invitationCodes.Add(new InvitationExportRow(row.RegistrationNumber, row.FullName, code));
            }

            await transaction.CommitAsync(cancellationToken);
            return Ok(new
            {
                success = true,
                message = "Roster processed. Download the one-time codes now; they cannot be retrieved again.",
                data = new
                {
                    createdOrRotated = invitationCodes.Count,
                    alreadyRedeemed = alreadyRedeemedCount,
                    existingAccounts = existingAccountCount,
                    codes = invitationCodes
                },
                errors = Array.Empty<string>()
            });
        }
        catch (SqlException exception) when (exception.Number == 208)
        {
            _logger.LogError(exception, "Student invitation table or a required database table is missing.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, Failure(
                "The invitation database schema is missing. Run Database/Scripts/16_StudentInvitations.sql against the same database used by the API."));
        }
        catch (SqlException exception) when (exception.Number == 207)
        {
            _logger.LogError(exception, "Student invitation database schema has missing or renamed columns.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, Failure(
                "The existing StudentInvitations table has an incompatible schema. Run the schema diagnostic query in Database/Scripts/16_StudentInvitations.sql and repair the missing columns."));
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            _logger.LogWarning(exception, "Duplicate roster entry encountered during invitation import.");
            return Conflict(Failure("A duplicate registration number or invitation record already exists. Check the roster for duplicates and retry."));
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            _logger.LogError(exception, "Student invitation import violated a database relationship constraint.");
            return StatusCode(StatusCodes.Status409Conflict, Failure(
                "A department relationship is invalid. Verify that every Program Code exists in dbo.Departments and that the invitation foreign key references dbo.Departments.DepartmentId."));
        }
        catch (SqlException exception)
        {
            _logger.LogError(exception, "Student invitation import failed with SQL error {SqlErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, Failure(
                $"The database rejected the roster import (SQL error {exception.Number}). Check the API log and database setup script."));
        }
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
            "SELECT COUNT(1) FROM dbo.Users WHERE UserId = @UserId AND [Role] = N'Admin' AND AccountStatus = N'Active';",
            connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1;
    }

    private static async Task<List<RosterRow>> ParseCsvRosterAsync(
        IFormFile file, CancellationToken cancellationToken)
    {
        var rows = new List<RosterRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var stream = file.OpenReadStream();
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);

        var headerLine = await reader.ReadLineAsync(cancellationToken);
        if (headerLine is null)
            throw new InvalidDataException("The CSV is empty.");

        string[] headers;
        try { headers = ParseCsvLine(headerLine).Select(NormalizeHeader).ToArray(); }
        catch (FormatException) { throw new InvalidDataException("The CSV header row has invalid quoting."); }

        var indexes = ResolveHeaderIndexes(headers);
        var rowNumber = 1;
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            rowNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (rows.Count >= MaxRosterRows)
                throw new InvalidDataException($"The roster may contain no more than {MaxRosterRows} students.");

            string[] fields;
            try { fields = ParseCsvLine(line); }
            catch (FormatException) { throw new InvalidDataException($"CSV row {rowNumber} has invalid quoting."); }

            var maximumIndex = Math.Max(indexes.Registration, Math.Max(indexes.Name, indexes.Program));
            if (fields.Length <= maximumIndex)
                throw new InvalidDataException($"CSV row {rowNumber} is missing required values.");

            AddValidatedRow(rows, seen, fields[indexes.Registration], fields[indexes.Name],
                fields[indexes.Program], rowNumber);
        }

        if (rows.Count == 0) throw new InvalidDataException("The CSV contains no student rows.");
        return rows;
    }

    private static List<RosterRow> ParseExcelRoster(IFormFile file)
    {
        using var stream = file.OpenReadStream();
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault();
        var headerRow = worksheet?.FirstRowUsed();
        if (worksheet is null || headerRow is null)
            throw new InvalidDataException("The XLSX workbook is empty.");

        var firstColumn = headerRow.FirstCellUsed()?.Address.ColumnNumber ?? 1;
        var lastColumn = headerRow.LastCellUsed()?.Address.ColumnNumber ?? firstColumn;
        var headers = Enumerable.Range(firstColumn, lastColumn - firstColumn + 1)
            .Select(column => NormalizeHeader(headerRow.Cell(column).GetFormattedString())).ToArray();
        var indexes = ResolveHeaderIndexes(headers, firstColumn - 1);
        var rows = new List<RosterRow>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? headerRow.RowNumber();

        for (var rowNumber = headerRow.RowNumber() + 1; rowNumber <= lastRow; rowNumber++)
        {
            var row = worksheet.Row(rowNumber);
            if (row.IsEmpty()) continue;
            if (rows.Count >= MaxRosterRows)
                throw new InvalidDataException($"The roster may contain no more than {MaxRosterRows} students.");

            string Cell(int zeroBasedIndex) => row.Cell(zeroBasedIndex + 1).GetFormattedString().Trim();
            AddValidatedRow(rows, seen, Cell(indexes.Registration), Cell(indexes.Name),
                Cell(indexes.Program), rowNumber);
        }

        if (rows.Count == 0) throw new InvalidDataException("The XLSX workbook contains no student rows.");
        return rows;
    }

    private static (int Registration, int Name, int Program) ResolveHeaderIndexes(
        string[] headers, int offset = 0)
    {
        static int Find(string[] values, params string[] accepted)
        {
            for (var i = 0; i < values.Length; i++)
                if (accepted.Contains(values[i], StringComparer.OrdinalIgnoreCase)) return i;
            return -1;
        }

        var registration = Find(headers, "regno", "registrationnumber", "registrationno", "regnumber");
        var name = Find(headers, "names", "name", "fullname", "studentname");
        var program = Find(headers, "programcode", "departmentcode", "program", "department");
        if (registration < 0 || name < 0 || program < 0)
            throw new InvalidDataException(
                "Roster headers must include Reg No, Names, and Program Code (or equivalent Registration Number, Full Name, and Department Code headers).");
        return (registration + offset, name + offset, program + offset);
    }

    private static void AddValidatedRow(
        List<RosterRow> rows, HashSet<string> seen, string registrationNumber,
        string fullName, string suppliedProgramCode, int rowNumber)
    {
        registrationNumber = registrationNumber.Trim();
        fullName = fullName.Trim();
        var suppliedCode = DepartmentCodeHelper.NormalizeCode(suppliedProgramCode);

        if (registrationNumber.Length > 50 || string.IsNullOrWhiteSpace(fullName) || fullName.Length > 150 ||
            !RegistrationNumberHelper.TryGetDepartmentCode(registrationNumber, out var expectedCode) ||
            !string.Equals(suppliedCode, expectedCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                $"Roster row {rowNumber} has an invalid name, registration number, or mismatched program code.");

        if (!seen.Add(registrationNumber))
            throw new InvalidDataException($"The roster contains duplicate registration number {registrationNumber} on row {rowNumber}.");

        rows.Add(new RosterRow(registrationNumber, fullName, expectedCode));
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
                else insideQuotes = !insideQuotes;
            }
            else if (character == ',' && !insideQuotes)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else field.Append(character);
        }
        if (insideQuotes) throw new FormatException("Unclosed quoted field.");
        fields.Add(field.ToString());
        return fields.ToArray();
    }

    private static string NormalizeHeader(string header) =>
        new(header.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static async Task<(string FullName, int DepartmentId, bool Redeemed)?> ReadInvitationAsync(
        SqlConnection connection, SqlTransaction transaction, string registrationNumber,
        CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT FullName, DepartmentId, RedeemedAtUtc
            FROM dbo.StudentInvitations WITH (UPDLOCK, HOLDLOCK)
            WHERE RegistrationNumber = @RegistrationNumber;";
        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = registrationNumber;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return (reader.GetString(0), reader.GetInt32(1), !reader.IsDBNull(2));
    }

    private static void AddRosterParameters(
        SqlCommand command, RosterRow row, int departmentId, string hash, DateTime expiresAt)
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
