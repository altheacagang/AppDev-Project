
using System.ComponentModel.DataAnnotations;

namespace LaGilap.Models
{
    public class Stall
    {
        public int StallId { get; set; }

        // Actual Lagoon Stall Number (01-27)
        [Range(1, 27)]
        public int? StallNumber { get; set; }

        // Identifies Student Latag sellers
        public bool IsStudentLatag { get; set; } = false;

        [Required]
        public string OwnerId { get; set; } = string.Empty;

        public ApplicationUser? Owner { get; set; }

        [Required, StringLength(100)]
        public string StallName { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        public TimeSpan? OpenTime { get; set; }
        public TimeSpan? CloseTime { get; set; }

        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }

        [StringLength(250)]
        public string? Landmark { get; set; }

        public bool IsActive { get; set; } = true;

        // Stall Picture
        public StallImage? Image { get; set; }

        public ICollection<Product> Products { get; set; }
            = new List<Product>();

        public ICollection<Latag> Latags { get; set; }
            = new List<Latag>();

        public ICollection<Review> Reviews { get; set; }
            = new List<Review>();
    }
}
