using LaGilap.Models;
using LaGilap.Services;
using NUnit.Framework;

namespace LaGilap.Tests
{
    [TestFixture]
    public class PickupSlotsTests
    {
        // A stall that is open from 8:00 AM to 5:00 PM
        private static Stall StallOpen(int openHour = 8, int closeHour = 17) => new Stall
        {
            OwnerId = "owner-1",
            StallName = "Test Stall",
            OpenTime = TimeSpan.FromHours(openHour),
            CloseTime = TimeSpan.FromHours(closeHour)
        };

        [Test]
        public void For_StallWithoutOpeningHours_ReturnsNoSlots()
        {
            // Arrange
            var stall = new Stall { OwnerId = "owner-1", StallName = "No hours" };
            var now = new DateTime(2026, 12, 19, 8, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots, Is.Empty);
        }

        [Test]
        public void For_OvernightSchedule_ReturnsNoSlots()
        {
            // Arrange: closes before it opens
            var stall = StallOpen(openHour: 20, closeHour: 6);
            var now = new DateTime(2026, 12, 19, 8, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots, Is.Empty);
        }

        [Test]
        public void For_EarliestSlotIsFifteenMinutesFromNow()
        {
            // Arrange
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 10, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots.First(), Is.EqualTo(new DateTime(2026, 12, 19, 10, 15, 0)));
        }

        [Test]
        public void For_BeforeOpening_FirstSlotIsOpeningTime()
        {
            // Arrange
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots.First(), Is.EqualTo(new DateTime(2026, 12, 19, 8, 0, 0)));
        }

        [Test]
        public void For_AfterClosing_FirstSlotIsTomorrowMorning()
        {
            // Arrange
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 18, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots.First(), Is.EqualTo(new DateTime(2026, 12, 20, 8, 0, 0)));
        }

        [Test]
        public void For_SlotsAreExactlyFifteenMinutesApart()
        {
            // Arrange
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            for (int i = 1; i < slots.Count; i++)
            {
                var gap = slots[i] - slots[i - 1];
                if (slots[i].Date == slots[i - 1].Date)
                {
                    Assert.That(gap, Is.EqualTo(TimeSpan.FromMinutes(PickupSlots.SlotMinutes)));
                }
            }
        }

        [Test]
        public void For_CoversTodayAndTomorrow()
        {
            // Arrange: open 8:00 - 9:00 gives 5 slots a day (8:00, 8:15, 8:30, 8:45, 9:00)
            var stall = StallOpen(openHour: 8, closeHour: 9);
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots.Count, Is.EqualTo(10));
            Assert.That(slots.Last(), Is.EqualTo(new DateTime(2026, 12, 20, 9, 0, 0)));
        }

        [Test]
        public void For_NeverOffersATimeInThePast()
        {
            // Arrange
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 12, 7, 0);

            // Act
            var slots = PickupSlots.For(stall, now);

            // Assert
            Assert.That(slots.All(s => s >= now.AddMinutes(PickupSlots.MinLeadMinutes)), Is.True);
        }

        [Test]
        public void IsValid_ExactSlot_ReturnsTrue()
        {
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            var result = PickupSlots.IsValid(stall, new DateTime(2026, 12, 19, 8, 30, 0), now);

            Assert.That(result, Is.True);
        }

        [Test]
        public void IsValid_TimeBetweenSlots_ReturnsFalse()
        {
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            var result = PickupSlots.IsValid(stall, new DateTime(2026, 12, 19, 8, 20, 0), now);

            Assert.That(result, Is.False);
        }

        [Test]
        public void IsValid_TooSoon_ReturnsFalse()
        {
            // The order is being placed at 10:00, so 10:00 is less than 15 minutes away
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 10, 0, 0);

            var result = PickupSlots.IsValid(stall, new DateTime(2026, 12, 19, 10, 0, 0), now);

            Assert.That(result, Is.False);
        }

        [Test]
        public void IsValid_OutsideOpeningHours_ReturnsFalse()
        {
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            var result = PickupSlots.IsValid(stall, new DateTime(2026, 12, 19, 22, 0, 0), now);

            Assert.That(result, Is.False);
        }

        [Test]
        public void IsValid_IgnoresSeconds()
        {
            var stall = StallOpen();
            var now = new DateTime(2026, 12, 19, 6, 0, 0);

            var result = PickupSlots.IsValid(stall, new DateTime(2026, 12, 19, 8, 15, 42), now);

            Assert.That(result, Is.True);
        }
    }
}
