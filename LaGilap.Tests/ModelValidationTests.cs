using System.ComponentModel.DataAnnotations;
using LaGilap.Models;
using NUnit.Framework;

namespace LaGilap.Tests
{
    [TestFixture]
    public class ModelValidationTests
    {
        // Runs the Data Annotation rules of a model, like ASP.NET Core does
        private static List<ValidationResult> Validate(object model)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(
                model, new ValidationContext(model), results, validateAllProperties: true);
            return results;
        }

        [TestCase(1, true)]
        [TestCase(100, true)]
        [TestCase(0, false)]
        [TestCase(101, false)]
        [TestCase(-5, false)]
        public void OrderItem_Quantity_MustBeBetween1And100(int quantity, bool expectedValid)
        {
            // Arrange
            var item = new OrderItem { Quantity = quantity, UnitPrice = 59m };

            // Act
            var errors = Validate(item);

            // Assert
            Assert.That(errors.Count == 0, Is.EqualTo(expectedValid));
        }

        [TestCase(1, true)]
        [TestCase(27, true)]
        [TestCase(0, false)]
        [TestCase(28, false)]
        public void Stall_StallNumber_MustBeBetween1And27(int number, bool expectedValid)
        {
            var stall = new Stall { OwnerId = "owner-1", StallName = "Kape", StallNumber = number };

            var errors = Validate(stall);

            Assert.That(errors.Count == 0, Is.EqualTo(expectedValid));
        }

        [Test]
        public void Stall_WithoutName_IsInvalid()
        {
            var stall = new Stall { OwnerId = "owner-1", StallName = "" };

            var errors = Validate(stall);

            Assert.That(errors.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Stall_NameLongerThan100Characters_IsInvalid()
        {
            var stall = new Stall { OwnerId = "owner-1", StallName = new string('A', 101) };

            var errors = Validate(stall);

            Assert.That(errors.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Stall_StudentLatagWithoutStallNumber_IsValid()
        {
            // Student Latag sellers do not have a physical stall number
            var stall = new Stall
            {
                OwnerId = "owner-1",
                StallName = "Asher's Flower Boquets",
                IsStudentLatag = true,
                StallNumber = null
            };

            var errors = Validate(stall);

            Assert.That(errors, Is.Empty);
        }
    }
}
