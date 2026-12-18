using LaGilap.Models;

namespace LaGilap.Services
{
    // Converts a Student Latag's saved location to its place on the
    // Lagoon map picture. Every map uses this, so the pins always match.
    public static class LagoonPins
    {
        private const decimal BaseLatitude = 14.5960m;
        private const decimal BaseLongitude = 121.0090m;
        private const decimal Range = 0.0040m;

        // Location given to every new seller at registration
        private const decimal DefaultLatitude = 14.5973m;
        private const decimal DefaultLongitude = 121.0101m;

        public const int MinX = 8;
        public const int MaxX = 92;
        public const int MinY = 15;
        public const int MaxY = 96;

        // False until the seller chooses a spot on the map
        public static bool IsPinned(Stall stall) =>
            stall.Latitude.HasValue &&
            stall.Longitude.HasValue &&
            !(stall.Latitude == DefaultLatitude &&
              stall.Longitude == DefaultLongitude);

        public static int X(Stall stall) => ToPercent(
            stall.Longitude ?? DefaultLongitude, BaseLongitude, MinX, MaxX);

        public static int Y(Stall stall) => ToPercent(
            stall.Latitude ?? DefaultLatitude, BaseLatitude, MinY, MaxY);

        public static decimal ToLongitude(int x) =>
            BaseLongitude + Math.Clamp(x, MinX, MaxX) / 100m * Range;

        public static decimal ToLatitude(int y) =>
            BaseLatitude + Math.Clamp(y, MinY, MaxY) / 100m * Range;

        private static int ToPercent(
            decimal value, decimal start, int min, int max) =>
            (int)Math.Clamp(
                Math.Round((value - start) / Range * 100m), min, max);
    }
}
