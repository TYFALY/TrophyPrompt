using System;

namespace TROPHYParser
{
    // Trophy files store UTC. The original parser shifted by the zone's
    // whole-hour base offset, so times were an hour off under daylight saving
    // and 30/45 minutes off in zones such as India (+5:30) or Nepal (+5:45).
    // These use the real offset in effect at that moment.
    public static class PsTime
    {
        public static DateTime ToLocal(DateTime utc)
        {
            return ToLocal(utc, TimeZoneInfo.Local);
        }

        public static DateTime ToUtc(DateTime local)
        {
            return ToUtc(local, TimeZoneInfo.Local);
        }

        public static DateTime ToLocal(DateTime utc, TimeZoneInfo zone)
        {
            if (utc.Ticks == 0)
            {
                return new DateTime(0);
            }
            TimeSpan offset = zone.GetUtcOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
            return new DateTime(Shift(utc.Ticks, offset.Ticks), DateTimeKind.Unspecified);
        }

        public static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
        {
            if (local.Ticks == 0)
            {
                return new DateTime(0);
            }
            // GetUtcOffset never throws: a time skipped or repeated by a clock
            // change gets the zone's standard offset.
            TimeSpan offset = zone.GetUtcOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified));
            return new DateTime(Shift(local.Ticks, -offset.Ticks), DateTimeKind.Unspecified);
        }

        private static long Shift(long ticks, long by)
        {
            long r = ticks + by;
            if (r < 0)
            {
                return 0;
            }
            if (r > DateTime.MaxValue.Ticks)
            {
                return DateTime.MaxValue.Ticks;
            }
            return r;
        }
    }
}
