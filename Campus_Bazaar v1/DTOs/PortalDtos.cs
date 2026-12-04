namespace Campus_Bazaar_v1.DTOs
{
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
}