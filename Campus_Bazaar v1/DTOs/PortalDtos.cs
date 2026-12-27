namespace Campus_Bazaar_v1.DTOs;

public class FacultyProfileDto
{
    public int MentorId { get; set; }
    public int? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Designation { get; set; } = "Faculty Mentor";
    public int DepartmentId { get; set; }
    public string Department { get; set; } = string.Empty;
    public string DeptFull { get; set; } = string.Empty;
    public string Avatar { get; set; } = "assets/male m.jpg";
    public string Bio { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public string OfficeHours { get; set; } = string.Empty;
    public string AvailabilityStatus { get; set; } = "Available";
    public string? Preferences { get; set; }
    public bool IsActive { get; set; } = true;
}

public class FacultyDirectoryResponseDto
{
    public bool Success { get; set; } = true;
    public List<FacultyProfileDto> Faculty { get; set; } = new();
    public List<FacultyProfileDto> Mentors { get; set; } = new();
}

public class FacultySummaryDto
{
    public int FacultyId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Designation { get; set; } = "Faculty Mentor";
    public string Email { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public string OfficeHours { get; set; } = string.Empty;
    public bool IsAvailableForMentorship { get; set; } = true;
}

public class FacultyDetailDto : FacultySummaryDto
{
    public string OfficeLocation { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public string MentorshipPreferences { get; set; } = string.Empty;
    public string AccountStatus { get; set; } = "Active";
}

public class AnnouncementItemDto
{
    public int Id { get; set; }
    public string Date { get; set; } = string.Empty;
    public string Department { get; set; } = "ALL";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
}

public class AnnouncementsResponseDto
{
    public bool Success { get; set; } = true;
    public List<AnnouncementItemDto> Announcements { get; set; } = new();
}

public class AnnouncementDto
{
    public int AnnouncementId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = "ALL";
    public string DepartmentName { get; set; } = "All Departments";
    public string PostedBy { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public DateTime CreatedAt { get; set; }
}

public class CreateAnnouncementRequestDto
{
    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(200, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(4000, MinimumLength = 1)]
    public string Body { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.StringLength(10)]
    public string Department { get; set; } = "ALL";
}

public class RecentResourceSummaryDto
{
    public int ResourceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string Status { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public long ViewCount { get; set; }
    public long DownloadCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DashboardRecentResourceDto
{
    public int ResourceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string FileType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Views { get; set; }
    public int Downloads { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DashboardSummaryDto
{
    public bool Success { get; set; } = true;
    public int? UserId { get; set; }
    public string? DepartmentCode { get; set; }
    public int UploadsCount { get; set; }
    public int PublishedUploadsCount { get; set; }
    public int FlaggedUploadsCount { get; set; }
    public long ViewsCount { get; set; }
    public long DownloadsCount { get; set; }
    public int? QuizCount { get; set; }
    public int DepartmentResourcesCount { get; set; }
    public int ActiveMentorsCount { get; set; }
    public List<RecentResourceSummaryDto> RecentResources { get; set; } = new();
}

public class StudentDashboardSummaryDto
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string RegistrationNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int TotalUploads { get; set; }
    public int PublishedUploads { get; set; }
    public int FlaggedUploads { get; set; }
    public int TotalViews { get; set; }
    public int TotalDownloads { get; set; }
    public int DepartmentResourceCount { get; set; }
    public int ActiveMentorsCount { get; set; }
    public List<DashboardRecentResourceDto> RecentUploads { get; set; } = new();
}