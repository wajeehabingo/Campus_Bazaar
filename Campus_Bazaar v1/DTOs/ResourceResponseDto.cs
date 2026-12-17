namespace Campus_Bazaar_v1.DTOs
{
    public class ResourceResponseDto
    {
        public int ResourceId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Course { get; set; } = string.Empty;
        public string CourseCode { get; set; } = string.Empty;
        public string DepartmentCode { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Keywords { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public string UploaderName { get; set; } = string.Empty;
        public string FileType { get; set; } = string.Empty;
        public DateTime UploadDate { get; set; }
    }
}