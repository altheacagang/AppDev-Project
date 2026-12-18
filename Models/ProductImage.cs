using System.ComponentModel.DataAnnotations;

namespace LaGilap.Models
{
    public class ProductImage
    {
        [Key]
        public int ProductId { get; set; }

        public Product? Product { get; set; }

        [Required]
        public byte[] Data { get; set; } = Array.Empty<byte>();

        [Required]
        [StringLength(100)]
        public string ContentType { get; set; } = string.Empty;
    }
}