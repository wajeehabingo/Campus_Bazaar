using System.ComponentModel.DataAnnotations;

namespace Campus_Bazaar_v1.DTOs
{
    public class RegisterRequestDto
    {
        [Required]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string RegistrationNumber { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(6)]
        [MaxLength(100)]
        public string Password { get; set; } = string.Empty;

        public int? DepartmentId { get; set; }

        [MaxLength(10)]
        public string? DepartmentCode { get; set; }

        [MaxLength(20)]
        public string? Role { get; set; }
    }

    public class LoginRequestDto
    {
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(50)]
        public string? RegistrationNumber { get; set; }

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    public class UpdateProfileRequestDto
    {
        [Required]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        public int? DepartmentId { get; set; }

        [MaxLength(10)]
        public string? DepartmentCode { get; set; }
    }

    public class UserProfileDto
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string RegistrationNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string AccountStatus { get; set; } = string.Empty;
        public int DepartmentId { get; set; }
        public string DepartmentCode { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class AuthResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public string TokenType { get; set; } = "Bearer";
        public DateTime ExpiresAtUtc { get; set; }
        public UserProfileDto User { get; set; } = new();
    }
}