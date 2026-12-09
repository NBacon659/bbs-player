using System;

namespace BbsPlayer.Core.Common
{
    public static class TimeFormat
    {
        /// <summary>Formats milliseconds as m:ss, or h:mm:ss once past an hour. Negative values show as 0:00.</summary>
        public static string Clock(long milliseconds)
        {
            var t = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
            return t.TotalHours >= 1
                ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
                : $"{t.Minutes}:{t.Seconds:00}";
        }
    }
}
