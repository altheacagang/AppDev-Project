using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace LaGilap.Models
{
    public class RegisterViewModel
    {
        [Required, StringLength(100)]
        [Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, Phone]
        [Display(Name = "Contact number")]
        public string ContactNumber { get; set; } = string.Empty;

        [StringLength(30)]
        [Display(Name = "PUP Student Number")]
        public string? StudentNumber { get; set; }

        [Required]
        public string Role { get; set; } = "Student";

        [Required, StringLength(100, MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Confirm password")]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Display(Name = "Upload Proof of Identity as PUPian")]
        public IFormFile? ProofFile { get; set; }
    }
}