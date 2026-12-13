using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Campus_Bazaar_v1.Models
{
    [Table("Courses")]
    public class Course
    {
        [Key]
        [Column("CourseId")]
        public int CourseId { get; set; }

        [Required]
        [MaxLength(150)]
        [Column("CourseName")]
        public string CourseName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        [Column("CourseCode")]
        public string CourseCode { get; set; } = string.Empty;

        [Column("DepartmentId")]
        public int DepartmentId { get; set; }

        [ForeignKey(nameof(DepartmentId))]
        public Department? Department { get; set; }

        public ICollection<Resource> Resources { get; set; } = new List<Resource>();
    }
}