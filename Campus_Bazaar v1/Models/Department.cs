using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Campus_Bazaar_v1.Models
{
    [Table("Departments")]
    public class Department
    {
        [Key]
        [Column("DepartmentId")]
        public int DepartmentId { get; set; }

        [Required]
        [MaxLength(100)]
        [Column("DepartmentName")]
        public string DepartmentName { get; set; } = string.Empty;

        [Required]
        [MaxLength(10)]
        [Column("DepartmentCode")]
        public string DepartmentCode { get; set; } = string.Empty;

        public ICollection<User> Users { get; set; } = new List<User>();
        public ICollection<Course> Courses { get; set; } = new List<Course>();
    }
}