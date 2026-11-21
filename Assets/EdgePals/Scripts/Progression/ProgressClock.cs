using System;

namespace EdgePals.Progression
{
    /// <summary>
    /// "Today" for daily missions, the daily gift and the weekly letter hunt (P12): the
    /// device's local date, plus a debug offset (debug overlay keys, editor menu and tests)
    /// so a day change can be tried without touching the phone's clock.
    /// </summary>
    public static class ProgressClock
    {
        private static readonly DateTime Epoch = new DateTime(2024, 1, 1); // a Monday

        /// <summary>Days added to the real date. Never saved.</summary>
        public static int OffsetDays { get; set; }

        /// <summary>Overrides "now" entirely (tests). Null = real clock.</summary>
        public static DateTime? Override { get; set; }

        public static DateTime Today => (Override ?? DateTime.Now).Date.AddDays(OffsetDays);

        /// <summary>yyyymmdd of today, e.g. 20261113.</summary>
        public static int DayKey => KeyOf(Today);

        /// <summary>Days since 2024-01-01 (for the gift rotation).</summary>
        public static int DayNumber => (int)(Today - Epoch).TotalDays;

        /// <summary>Monday-based week number since 2024-01-01 (letter hunt).</summary>
        public static int WeekKey => (int)Math.Floor((Today - Epoch).TotalDays / 7.0);

        public static int KeyOf(DateTime date)
        {
            return date.Year * 10000 + date.Month * 100 + date.Day;
        }
    }
}
