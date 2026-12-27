namespace Campus_Bazaar_v1.DTOs
{
	public class ResourceDetailDto
	{
		public int ResourceId { get; set; }
		public string Title { get; set; } = string.Empty;
		public string? Description { get; set; }
		public string Course { get; set; } = string.Empty;
		public string CourseCode { get; set; } = string.Empty;
		public string DepartmentCode { get; set; } = string.Empty;
		public string FileType { get; set; } = string.Empty;
		public long FileSize { get; set; }
		public string UploaderName { get; set; } = string.Empty;
		public int UploadedByUserId { get; set; }
		public string Status { get; set; } = string.Empty;
		public DateTime UploadDate { get; set; }
		public int ViewCount { get; set; }
		public int DownloadCount { get; set; }
	}
}