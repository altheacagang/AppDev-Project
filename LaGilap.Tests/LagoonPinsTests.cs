using LaGilap.Models;
using LaGilap.Services;
using NUnit.Framework;

namespace LaGilap.Tests
{
    [TestFixture]
    public class LagoonPinsTests
    {
        private static Stall StallAt(decimal? latitude, decimal? longitude) => new Stall
        {
            OwnerId = "owner-1",
            StallName = "Latag",
            Latitude = latitude,
            Longitude = longitude
        };

        [Test]
        public void IsPinned_NoLocation_ReturnsFalse()
        {
            var stall = StallAt(null, null);

            Assert.That(LagoonPins.IsPinned(stall), Is.False);
        }

        [Test]
        public void IsPinned_RegistrationDefaultLocation_ReturnsFalse()
        {
            // New sellers get this location at registration, so it does not count as pinned
            var stall = StallAt(14.5973m, 121.0101m);

            Assert.That(LagoonPins.IsPinned(stall), Is.False);
        }

        [Test]
        public void IsPinned_ChosenLocation_ReturnsTrue()
        {
            var stall = StallAt(LagoonPins.ToLatitude(50), LagoonPins.ToLongitude(40));

            Assert.That(LagoonPins.IsPinned(stall), Is.True);
        }

        [TestCase(8, 15)]
        [TestCase(50, 50)]
        [TestCase(61, 87)]
        [TestCase(92, 96)]
        public void XAndY_ReturnTheSamePositionThatWasSaved(int x, int y)
        {
            // Arrange: save a pin, then read it back
            var stall = StallAt(LagoonPins.ToLatitude(y), LagoonPins.ToLongitude(x));

            // Act + Assert
            Assert.That(LagoonPins.X(stall), Is.EqualTo(x));
            Assert.That(LagoonPins.Y(stall), Is.EqualTo(y));
        }

        [Test]
        public void ToLongitude_BelowLeftEdge_IsClampedToLeftEdge()
        {
            Assert.That(LagoonPins.ToLongitude(0),
                        Is.EqualTo(LagoonPins.ToLongitude(LagoonPins.MinX)));
        }

        [Test]
        public void ToLongitude_BeyondRightEdge_IsClampedToRightEdge()
        {
            Assert.That(LagoonPins.ToLongitude(500),
                        Is.EqualTo(LagoonPins.ToLongitude(LagoonPins.MaxX)));
        }

        [Test]
        public void ToLatitude_OutsideMap_IsClamped()
        {
            Assert.That(LagoonPins.ToLatitude(-20),
                        Is.EqualTo(LagoonPins.ToLatitude(LagoonPins.MinY)));
            Assert.That(LagoonPins.ToLatitude(300),
                        Is.EqualTo(LagoonPins.ToLatitude(LagoonPins.MaxY)));
        }

        [Test]
        public void X_And_Y_AlwaysStayInsideTheMap()
        {
            // A saved location far away from the Lagoon must still be drawn on the map
            var stall = StallAt(20m, 130m);

            Assert.That(LagoonPins.X(stall), Is.EqualTo(LagoonPins.MaxX));
            Assert.That(LagoonPins.Y(stall), Is.EqualTo(LagoonPins.MaxY));
        }
    }
}
