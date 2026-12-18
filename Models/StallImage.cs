using System.ComponentModel.DataAnnotations;

namespace LaGilap.Models
{
    public class StallImage
    {
        [Key]
        public int StallId { get; set; }

        public Stall? Stall { get; set; }

        [Required]
        public byte[] Data { get; set; } = Array.Empty<byte>();

        [Required, StringLength(50)]
        public string ContentType { get; set; } = string.Empty;
    }
}