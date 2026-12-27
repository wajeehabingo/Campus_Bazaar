using System.Data;
using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly JwtTokenService _jwtTokenService;
        private readonly PasswordHasher<User> _passwordHasher;
        private static readonly PasswordHasher<InvitationCodeSubject> InvitationCodeHasher = new();

        public AuthController(ApplicationDbContext context, JwtTokenService jwtTokenService)
        {
            _context = context;
            _jwtTokenService = jwtTokenService;
            _passwordHasher = new PasswordHasher<User>();
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(
            [FromBody] RegisterRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var normalizedRegNo = request.RegistrationNumber.Trim();
            if (!RegistrationNumberHelper.TryGetDepartmentCode(normalizedRegNo, out _))
            {
                return BadRequest(ApiResponse<object>.FailureResult(
                    "Registration number must match the configured university format."));
            }

            var connectionString = _context.Database.GetConnectionString()
                ?? throw new InvalidOperationException("Database connection string is not configured.");
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            try
            {
                const string invitationSql = @"
                    SELECT FullName, DepartmentId, InvitationCodeHash, ExpiresAtUtc, RedeemedAtUtc
                    FROM dbo.StudentInvitations WITH (UPDLOCK, HOLDLOCK)
                    WHERE UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@RegistrationNumber);";
                string fullName;
                int departmentId;
                string invitationHash;
                DateTime expiresAtUtc;
                bool isRedeemed;
                await using (var invitationCommand = new SqlCommand(invitationSql, connection, transaction))
                {
                    invitationCommand.Parameters.Add("@RegistrationNumber", System.Data.SqlDbType.NVarChar, 50).Value = normalizedRegNo;
                    await using var reader = await invitationCommand.ExecuteReaderAsync(cancellationToken);
                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        return Unauthorized(ApiResponse<object>.FailureResult("The roster invitation could not be verified."));
                    }

                    fullName = reader.GetString(0);
                    departmentId = reader.GetInt32(1);
                    invitationHash = reader.GetString(2);
                    expiresAtUtc = reader.GetDateTime(3);
                    isRedeemed = !reader.IsDBNull(4);
                }

                var invitationResult = InvitationCodeHasher.VerifyHashedPassword(
                    new InvitationCodeSubject(), invitationHash, request.InvitationCode.Trim());
                if (isRedeemed || expiresAtUtc <= DateTime.UtcNow || invitationResult == PasswordVerificationResult.Failed)
                {
                    return Unauthorized(ApiResponse<object>.FailureResult("The roster invitation could not be verified."));
                }

                int? existingUserId = null;
                await using (var existingUserCommand = new SqlCommand(
                    @"SELECT UserId, DepartmentId, [Role], AccountStatus
                      FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                      WHERE UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@RegistrationNumber);",
                    connection, transaction))
                {
                    existingUserCommand.Parameters.Add("@RegistrationNumber", System.Data.SqlDbType.NVarChar, 50).Value = normalizedRegNo;
                    await using var existingUserReader = await existingUserCommand.ExecuteReaderAsync(cancellationToken);
                    if (await existingUserReader.ReadAsync(cancellationToken))
                    {
                        if (existingUserReader.GetInt32(1) != departmentId ||
                            !string.Equals(existingUserReader.GetString(2), "Student", StringComparison.OrdinalIgnoreCase))
                            return Conflict(ApiResponse<object>.FailureResult("The roster invitation does not match an eligible student account."));
                        if (string.Equals(existingUserReader.GetString(3), "Suspended", StringComparison.OrdinalIgnoreCase))
                            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.FailureResult("This account is suspended. Contact an administrator before registering."));
                        existingUserId = existingUserReader.GetInt32(0);
                    }
                }

                var user = new User
                {
                    UserId = existingUserId ?? 0,
                    FullName = fullName,
                    RegistrationNumber = normalizedRegNo,
                    Email = normalizedEmail,
                    Role = "Student",
                    DepartmentId = departmentId,
                    AccountStatus = "Active",
                    CreatedAt = DateTime.UtcNow
                };
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

                const string redeemSql = @"
                    UPDATE dbo.StudentInvitations
                    SET RedeemedAtUtc = SYSUTCDATETIME()
                    WHERE UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@RegistrationNumber)
                      AND RedeemedAtUtc IS NULL AND ExpiresAtUtc > SYSUTCDATETIME();";
                await using (var redeemCommand = new SqlCommand(redeemSql, connection, transaction))
                {
                    redeemCommand.Parameters.Add("@RegistrationNumber", System.Data.SqlDbType.NVarChar, 50).Value = normalizedRegNo;
                    if (await redeemCommand.ExecuteNonQueryAsync(cancellationToken) != 1)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return Unauthorized(ApiResponse<object>.FailureResult("The roster invitation could not be verified."));
                    }
                }

                var saveSql = existingUserId.HasValue
                    ? @"UPDATE dbo.Users
                        SET FullName = @FullName, Email = @Email, PasswordHash = @PasswordHash, AccountStatus = N'Active'
                        WHERE UserId = @UserId AND [Role] = N'Student';"
                    : @"INSERT INTO dbo.Users
                        (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus, CreatedAt)
                        VALUES (@FullName, @RegistrationNumber, @Email, @PasswordHash, N'Student', @DepartmentId, N'Active', @CreatedAt);";
                await using (var saveCommand = new SqlCommand(saveSql, connection, transaction))
                {
                    saveCommand.Parameters.Add("@FullName", System.Data.SqlDbType.NVarChar, 150).Value = user.FullName;
                    saveCommand.Parameters.Add("@Email", System.Data.SqlDbType.NVarChar, 150).Value = user.Email;
                    saveCommand.Parameters.Add("@PasswordHash", System.Data.SqlDbType.NVarChar, 255).Value = user.PasswordHash;
                    if (existingUserId.HasValue)
                    {
                        saveCommand.Parameters.Add("@UserId", System.Data.SqlDbType.Int).Value = existingUserId.Value;
                    }
                    else
                    {
                        saveCommand.Parameters.Add("@RegistrationNumber", System.Data.SqlDbType.NVarChar, 50).Value = user.RegistrationNumber;
                        saveCommand.Parameters.Add("@DepartmentId", System.Data.SqlDbType.Int).Value = user.DepartmentId;
                        saveCommand.Parameters.Add("@CreatedAt", System.Data.SqlDbType.DateTime2).Value = user.CreatedAt;
                    }
                    var affectedRows = await saveCommand.ExecuteNonQueryAsync(cancellationToken);
                    if (existingUserId.HasValue && affectedRows != 1)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return Conflict(ApiResponse<object>.FailureResult("The student account changed while the invitation was being used. Please try again."));
                    }
                }

                await transaction.CommitAsync(cancellationToken);
                return Ok(ApiResponse<object>.SuccessResult(
                    new { accountStatus = user.AccountStatus },
                    "Your roster invitation was accepted. Your account is active; you can now sign in."));
            }
            catch (SqlException exception) when (exception.Number == 207)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult(
                    "The StudentInvitations table exists but its columns do not match the current application. Back up the table and run the invitation schema diagnostic in Database/Scripts/16_StudentInvitations.sql."));
            }
            catch (SqlException exception) when (exception.Number == 208)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult(
                    "Student invitations are not configured in the database. Run Database/Scripts/16_StudentInvitations.sql against the database used by the API."));
            }
            catch (SqlException exception) when (exception.Number == 547)
            {
                return Conflict(ApiResponse<object>.FailureResult(
                    "The invitation references a department that no longer exists. Ask an administrator to verify the student roster and department records."));
            }
            catch (SqlException exception) when (exception.Number is 2601 or 2627)
            {
                return Conflict(ApiResponse<object>.FailureResult(
                    "An account with this email or registration number already exists."));
            }
        }

        [HttpPost("login")]
        public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Login(
            [FromBody] LoginRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var emailInput = request.Email?.Trim().ToLowerInvariant();
            var regNoInput = request.RegistrationNumber?.Trim();

            if (string.IsNullOrWhiteSpace(emailInput) && string.IsNullOrWhiteSpace(regNoInput))
            {
                return BadRequest(ApiResponse<AuthResponseDto>.FailureResult(
                    "Email or RegistrationNumber is required to log in."
                ));
            }

            var user = await _context.Users
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u =>
                    (!string.IsNullOrWhiteSpace(emailInput) && u.Email.ToLower() == emailInput) ||
                    (!string.IsNullOrWhiteSpace(regNoInput) && u.RegistrationNumber == regNoInput),
                    cancellationToken);

            if (user == null)
            {
                return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult(
                    "Invalid credentials."
                ));
            }

            if (!string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                var message = string.Equals(user.AccountStatus, "Pending", StringComparison.OrdinalIgnoreCase)
                    ? "Your account is awaiting administrator verification."
                    : $"Account is currently {user.AccountStatus}. Please contact an administrator.";
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<AuthResponseDto>.FailureResult(message));
            }

            var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (verifyResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized(ApiResponse<AuthResponseDto>.FailureResult(
                    "Invalid credentials."
                ));
            }

            if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
                await _context.SaveChangesAsync(cancellationToken);
            }

            var (token, expiresAt) = _jwtTokenService.GenerateToken(user);

            var response = new AuthResponseDto
            {
                Token = token,
                TokenType = "Bearer",
                ExpiresAtUtc = expiresAt,
                User = MapToProfileDto(user)
            };

            return Ok(ApiResponse<AuthResponseDto>.SuccessResult(response, "Login successful."));
        }

        [HttpGet("me")]
        [HttpGet("/api/users/me")]
        public async Task<ActionResult<ApiResponse<UserProfileDto>>> GetCurrentUser(
            CancellationToken cancellationToken = default)
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(ApiResponse<UserProfileDto>.FailureResult(
                    "Valid authentication token is required."
                ));
            }

            var user = await _context.Users
                .AsNoTracking()
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.UserId == userId.Value, cancellationToken);

            if (user == null)
            {
                return NotFound(ApiResponse<UserProfileDto>.FailureResult(
                    "User profile not found."
                ));
            }

            if (!string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<UserProfileDto>.FailureResult(
                    $"Account is currently {user.AccountStatus}."
                ));
            }

            return Ok(ApiResponse<UserProfileDto>.SuccessResult(
                MapToProfileDto(user),
                "User profile retrieved successfully."
            ));
        }

        [HttpPut("me")]
        [HttpPut("/api/users/me")]
        public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateCurrentUser(
            [FromBody] UpdateProfileRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(ApiResponse<UserProfileDto>.FailureResult(
                    "Valid authentication token is required."
                ));
            }

            var user = await _context.Users
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.UserId == userId.Value, cancellationToken);

            if (user == null)
            {
                return NotFound(ApiResponse<UserProfileDto>.FailureResult(
                    "User profile not found."
                ));
            }

            if (!string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<UserProfileDto>.FailureResult(
                    $"Account is currently {user.AccountStatus}."
                ));
            }

            if ((request.DepartmentId.HasValue && request.DepartmentId.Value != user.DepartmentId) ||
                (!string.IsNullOrWhiteSpace(request.DepartmentCode) &&
                 !string.Equals(
                     DepartmentCodeHelper.NormalizeCode(request.DepartmentCode),
                     DepartmentCodeHelper.NormalizeCode(user.Department?.DepartmentCode),
                     StringComparison.OrdinalIgnoreCase)))
            {
                return BadRequest(ApiResponse<UserProfileDto>.FailureResult(
                    "Department assignment is verified and cannot be changed through profile editing."));
            }

            user.FullName = request.FullName.Trim();
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(ApiResponse<UserProfileDto>.SuccessResult(
                MapToProfileDto(user),
                "User profile updated successfully."
            ));
        }

        private async Task<Department?> ResolveDepartmentAsync(
            int? departmentId,
            string? departmentCode,
            CancellationToken cancellationToken)
        {
            if (departmentId.HasValue && departmentId.Value > 0)
            {
                return await _context.Departments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d => d.DepartmentId == departmentId.Value, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var cleanCode = departmentCode.Trim();
                return await _context.Departments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d => d.DepartmentCode == cleanCode, cancellationToken);
            }

            return null;
        }

        private int? GetAuthenticatedUserId()
        {
            var candidates = new[]
            {
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                User.FindFirstValue("nameid"),
                User.FindFirstValue("sub")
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

        private sealed class InvitationCodeSubject { }

        private static UserProfileDto MapToProfileDto(User user)
        {
            return new UserProfileDto
            {
                UserId = user.UserId,
                FullName = user.FullName,
                RegistrationNumber = user.RegistrationNumber,
                Email = user.Email,
                Role = user.Role,
                AccountStatus = user.AccountStatus,
                DepartmentId = user.DepartmentId,
                DepartmentCode = user.Department?.DepartmentCode ?? string.Empty,
                DepartmentName = user.Department?.DepartmentName ?? string.Empty,
                CreatedAt = user.CreatedAt
            };
        }
    }
}
