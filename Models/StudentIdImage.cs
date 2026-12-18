using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LaGilap.Models
{
    public class StudentIdImage
    {
        [Key, ForeignKey(nameof(Verification))]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int VerificationId { get; set; }
        public StudentVerification? Verification { get; set; }

        [Required] public byte[] Data { get; set; } = Array.Empty<byte>();
        [Required, StringLength(50)] public string ContentType { get; set; } = string.Empty;
    }
}