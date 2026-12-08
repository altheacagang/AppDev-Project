using LaGilap.Models;

namespace LaGilap.Services
{
    // Works out which pickup times a stall offers (FR-019, AC-017)
    public static class PickupSlots
    {
        public const int SlotMinutes = 15;      // one slot every 15 minutes
        public const int MinLeadMinutes = 15;   // earliest pickup = now + 15 minutes
        public const int DaysAhead = 1;         // today and tomorrow

        // Current time in the Philippines, whatever the server's clock says
        public static DateTime ManilaNow()
        {
            try
            {
                return TimeZoneInfo.ConvertTime(DateTime.UtcNow,
                    TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila"));
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                return DateTime.Now;
            }
        }

        // All selectable pickup times for a stall
        public static List<DateTime> For(Stall stall, DateTime now)
        {
            var slots = new List<DateTime>();

            // A stall without opening hours, or with an overnight schedule, offers no slots
            if (stall.OpenTime == null || stall.CloseTime == null) return slots;
            if (stall.CloseTime <= stall.OpenTime) return slots;

            var earliest = now.AddMinutes(MinLeadMinutes);

            for (int day = 0; day <= DaysAhead; day++)
            {
                var date = now.Date.AddDays(day);
                var start = date + stall.OpenTime.Value;
                var end = date + stall.CloseTime.Value;

                for (var t = start; t <= end; t = t.AddMinutes(SlotMinutes))
                {
                    if (t >= earliest) slots.Add(t);
                }
            }
            return slots;
        }

        // Server-side check: is this exact time one of the offered slots?
        public static bool IsValid(Stall stall, DateTime pickup, DateTime now)
        {
            var cleaned = new DateTime(pickup.Year, pickup.Month, pickup.Day,
                                       pickup.Hour, pickup.Minute, 0);
            return For(stall, now).Contains(cleaned);
        }
    }
}