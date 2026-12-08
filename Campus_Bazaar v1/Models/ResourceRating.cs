using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Campus_Bazaar_v1.Models
{
    public class ResourceRating
    {
        [Key]
        public int RatingId { get; set; }

        public int ResourceId { get; set; }

        [ForeignKey(nameof(ResourceId))]
        public Resource? Resource { get; set; }

        public int? UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User? User { get; set; }

        [Required]
        [MaxLength(120)]
        public string ReviewerName { get; set; } = "Student";

        [Range(1, 5)]
        public int Rating { get; set; }

        [Required]
        [MaxLength(1000)]
        public string Comment { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
