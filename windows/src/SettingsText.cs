using System;
using System.Globalization;

namespace Bubblecast
{
    /// <summary>Maps receiver status text to a visual tone. Display only; it never affects relay behavior.</summary>
    public static class StatusToneClassifier
    {
        public static StatusTone Classify(string status)
        {
            if (String.IsNullOrEmpty(status)) return StatusTone.Neutral;
            string value = status.ToLowerInvariant();
            if (value.Contains("remains available") || value.Contains("still running") || value.Contains("busy") || value.Contains("update the mac"))
                return StatusTone.Warning;
            if (value.Contains("rejected") || value.Contains("unavailable") || value.Contains("could not") || value.Contains("couldn't") || value.Contains("failed"))
                return StatusTone.Destructive;
            if (value.StartsWith("listening", StringComparison.Ordinal) || value.Contains("saved") || value.Contains("copied"))
                return StatusTone.Success;
            return StatusTone.Neutral;
        }
    }

    /// <summary>
    /// Quiet-hours text entry. Shown in 12-hour form ("10:00 PM"); accepts 12-hour times with AM/PM
    /// ("10 pm", "7:05am") and, for anyone used to it, 24-hour H:mm or HH:mm. Stored values are unchanged.
    /// </summary>
    public static class QuietHoursText
    {
        private static readonly string[] TwelveHourFormats = { "h:mm tt", "h:mmtt", "h tt", "htt" };

        public static string Format(TimeSpan value)
        {
            return DateTime.Today.Add(value).ToString("h:mm tt", CultureInfo.InvariantCulture);
        }

        public static bool TryParse(string text, out TimeSpan value)
        {
            value = TimeSpan.Zero;
            if (text == null) return false;
            string trimmed = text.Trim();
            DateTime twelveHour;
            if (DateTime.TryParseExact(trimmed.ToUpperInvariant().Replace(".", ""), TwelveHourFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out twelveHour))
            {
                value = twelveHour.TimeOfDay;
                return true;
            }
            TimeSpan parsed;
            if (!TimeSpan.TryParseExact(trimmed, new string[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out parsed))
                return false;
            if (parsed < TimeSpan.Zero || parsed >= TimeSpan.FromDays(1)) return false;
            value = parsed;
            return true;
        }
    }
}
