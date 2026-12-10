using System.Globalization;

namespace RealEstateCRM.Helpers
{
    internal static class IstDateWindowHelper
    {
        private static readonly TimeSpan IstOffset = new(5, 30, 0);

        public static DateOnly GetTodayIst()
            => DateOnly.FromDateTime(DateTime.UtcNow + IstOffset);

        public static (DateOnly Date, DateTime StartUtc, DateTime EndUtc) ResolveDayWindowUtc(string? dateParam)
        {
            var targetDate = !string.IsNullOrWhiteSpace(dateParam) &&
                             DateOnly.TryParseExact(dateParam.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : GetTodayIst();

            var startUtc = DateTime.SpecifyKind(targetDate.ToDateTime(TimeOnly.MinValue) - IstOffset, DateTimeKind.Utc);
            var endUtc = startUtc.AddDays(1);
            return (targetDate, startUtc, endUtc);
        }

        public static (DateTime WeekStartUtc, DateTime WeekEndUtc) GetCurrentWeekWindowUtc()
        {
            var todayIst = GetTodayIst();
            int diff = (7 + (todayIst.DayOfWeek - DayOfWeek.Monday)) % 7;
            var mondayIst = todayIst.AddDays(-diff);
            var weekStartUtc = DateTime.SpecifyKind(mondayIst.ToDateTime(TimeOnly.MinValue) - IstOffset, DateTimeKind.Utc);
            return (weekStartUtc, weekStartUtc.AddDays(7));
        }
    }
}
