using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "Student",
            "Mentor",
            "Admin"
        };

        private readonly ApplicationDbContext _context;
        private readonly JwtTokenService _jwtTokenService;
        private readonly PasswordHasher<User> _passwordHasher;

        public AuthController(ApplicationDbContext context, JwtTokenService jwtTokenService)
        {
            _context = context;
            _jwtTokenService = jwtTokenService;
            _passwordHasher = new PasswordHasher<User>();
        }

        [HttpPost("register")]
        public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Register(
            [FromBody] RegisterRequestDto request,
            CancellationToken cancellationToken = default)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var normalizedRegNo = request.RegistrationNumber.Trim();

            var errors = new List<string>();
            if (await _context.Users.AsNoTracking().AnyAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken))
            {
                errors.Add("An account with this email already exists.");
            }

            if (await _context.Users.AsNoTracking().AnyAsync(u => u.RegistrationNumber == normalizedRegNo, cancellationToken))
            {
                errors.Add("An account with this registration number already exists.");
            }

            var department = await ResolveDepartmentAsync(request.DepartmentId, request.DepartmentCode, cancellationToken);
            if (department == null)
            {
                errors.Add("A valid DepartmentId or DepartmentCode is required.");
            }

            var role = NormalizeRole(request.Role);
            if (role == null)
            {
                errors.Add("Invalid role. Allowed roles are Student, Mentor, and Admin.");
            }

            if (errors.Count > 0)
            {
                return BadRequest(ApiResponse<AuthResponseDto>.FailureResult(
                    "Registration failed due to validation errors.",
                    errors
                ));
            }

            var user = new User
            {
                FullName = request.FullName.Trim(),
                RegistrationNumber = normalizedRegNo,
                Email = normalizedEmail,
                Role = role!,
                DepartmentId = department!.DepartmentId,
                AccountStatus = "Active",
                CreatedAt = DateTime.UtcNow
            };

            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);

            user.Department = department;
            var (token, expiresAt) = _jwtTokenService.GenerateToken(user);

            var response = new AuthResponseDto
            {
                Token = token,
                TokenType = "Bearer",
                ExpiresAtUtc = expiresAt,
                User = MapToProfileDto(user)
            };

            return CreatedAtAction(
                nameof(GetCurrentUser),
                new { },
                ApiResponse<AuthResponseDto>.SuccessResult(response, "User registered successfully.")
            );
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
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<AuthResponseDto>.FailureResult(
                    $"Account is currently {user.AccountStatus}. Please contact an administrator."
                ));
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

            var department = await ResolveDepartmentAsync(request.DepartmentId, request.DepartmentCode, cancellationToken);
            if (department == null)
            {
                return BadRequest(ApiResponse<UserProfileDto>.FailureResult(
                    "A valid DepartmentId or DepartmentCode is required."
                ));
            }

            user.FullName = request.FullName.Trim();
            user.DepartmentId = department.DepartmentId;
            user.Department = department;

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

        private static string? NormalizeRole(string? requestedRole)
        {
            if (string.IsNullOrWhiteSpace(requestedRole))
            {
                return "Student";
            }

            var trimmed = requestedRole.Trim();
            if (!AllowedRoles.Contains(trimmed))
            {
                return null;
            }

            return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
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