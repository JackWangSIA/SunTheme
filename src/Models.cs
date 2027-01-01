using System;
using System.Collections.Generic;
using System.Globalization;

namespace SunTheme
{
    internal enum SunThemeMode
    {
        Solar = 0,
        Custom = 1
    }

    internal sealed class ThemeValueBackup
    {
        public bool Exists { get; set; }
        public int Value { get; set; }
    }

    internal sealed class ThemeBackup
    {
        public ThemeValueBackup Apps { get; set; }
        public ThemeValueBackup System { get; set; }
    }

    internal sealed class ThemeSnapshot
    {
        public bool AppsLight;
        public bool SystemLight;

        public bool IsLight { get { return AppsLight && SystemLight; } }
        public bool IsDark { get { return !AppsLight && !SystemLight; } }
        public bool IsMixed { get { return !IsLight && !IsDark; } }

        public string Label
        {
            get
            {
                if (IsLight) return "浅色模式";
                if (IsDark) return "深色模式";
                return "混合模式";
            }
        }
    }

    /// <summary>Original DDC/CI values of one physical monitor, captured before SunTheme changes them.</summary>
    internal sealed class MonitorBackup
    {
        public string Device = "";
        public string Description = "";
        public bool BrightnessSupported;
        public int Brightness;
        public int MinBrightness;
        public int MaxBrightness;
        public bool ContrastSupported;
        public int Contrast;
        public int MinContrast;
        public int MaxContrast;

        public MonitorBackup Clone()
        {
            return (MonitorBackup)MemberwiseClone();
        }
    }

    /// <summary>One original Night Light CloudStore value (default or per-device settings/state).</summary>
    internal sealed class NightLightRecordBackup
    {
        public string KeyPath = "";
        public bool IsState;
        public string DataBase64 = "";

        public NightLightRecordBackup Clone()
        {
            return (NightLightRecordBackup)MemberwiseClone();
        }
    }

    /// <summary>
    /// Everything needed to undo the optional all-display rhythm: each monitor's DDC values and
    /// every Night Light settings/state value that existed before it was switched on.
    /// </summary>
    internal sealed class AmbientBackup
    {
        public readonly List<MonitorBackup> Monitors = new List<MonitorBackup>();
        public readonly List<NightLightRecordBackup> Records = new List<NightLightRecordBackup>();
        public bool Captured;

        public AmbientBackup Clone()
        {
            AmbientBackup copy = new AmbientBackup();
            copy.Captured = Captured;
            foreach (MonitorBackup monitor in Monitors) copy.Monitors.Add(monitor.Clone());
            foreach (NightLightRecordBackup record in Records) copy.Records.Add(record.Clone());
            return copy;
        }
    }

    internal sealed class SolarDay
    {
        public DateTime Date;
        public DateTime? Sunrise;
        public DateTime? Sunset;
        public DateTime? SolarNoon;
        public bool PolarDay;
        public bool PolarNight;

        public bool IsNormal { get { return Sunrise.HasValue && Sunset.HasValue; } }
    }

    internal sealed class ScheduleInfo
    {
        public SolarDay Today;
        public SolarDay Tomorrow;
        public bool DesiredLight;
        public string PhaseLabel;
        public bool NextKnown;
        public DateTime? NextAt;
        public bool NextIsLight;
        public string NextKind;
        public bool NextIsTomorrow;
    }

    /// <summary>
    /// The persistent configuration of an installed schedule. It lives in HKCU\Software\SunTheme
    /// (never in the exe folder), so a freshly downloaded SunTheme.exe can later recognise,
    /// update, or remove a schedule that was installed by a deleted copy.
    /// </summary>
    internal sealed class SunThemeState
    {
        public SunThemeMode Mode = SunThemeMode.Solar;
        public double Latitude;
        public double Longitude;
        public string LocationName = "";
        public int LightStartMinutes = 7 * 60;
        public int LightEndMinutes = 22 * 60;
        public ThemeBackup Backup;
        public bool AmbientEnabled;
        public AmbientBackup AmbientBackup;

        public bool HasLocation { get { return !string.IsNullOrEmpty(LocationName); } }

        public SunThemeState Clone()
        {
            SunThemeState copy = new SunThemeState();
            copy.Mode = Mode;
            copy.Latitude = Latitude;
            copy.Longitude = Longitude;
            copy.LocationName = LocationName ?? "";
            copy.LightStartMinutes = LightStartMinutes;
            copy.LightEndMinutes = LightEndMinutes;
            if (Backup != null)
            {
                copy.Backup = new ThemeBackup();
                copy.Backup.Apps = new ThemeValueBackup { Exists = Backup.Apps.Exists, Value = Backup.Apps.Value };
                copy.Backup.System = new ThemeValueBackup { Exists = Backup.System.Exists, Value = Backup.System.Value };
            }
            copy.AmbientEnabled = AmbientEnabled;
            if (AmbientBackup != null) copy.AmbientBackup = AmbientBackup.Clone();
            return copy;
        }

        /// <summary>True when the draft would produce the same schedule as an already saved state.</summary>
        public bool SameConfiguration(SunThemeState other)
        {
            if (other == null) return false;
            if (Mode != other.Mode) return false;
            if (AmbientEnabled != other.AmbientEnabled) return false;
            if (Mode == SunThemeMode.Custom)
                return LightStartMinutes == other.LightStartMinutes && LightEndMinutes == other.LightEndMinutes;
            return Math.Abs(Latitude - other.Latitude) < 1e-7 && Math.Abs(Longitude - other.Longitude) < 1e-7;
        }
    }

    internal sealed class LightSpan
    {
        public float Start;
        public float End;

        public LightSpan(float start, float end)
        {
            Start = start;
            End = end;
        }
    }

    internal sealed class TimelineMarker
    {
        public float At;
        public string Label;
        public int Kind; // 0 = light begins / sunrise (warm), 1 = dark begins / sunset (cool)
    }

    /// <summary>A rendered preview of either the solar or the custom daily schedule.</summary>
    internal sealed class PlanPreview
    {
        public bool Valid = true;
        public bool IsSolar;
        public bool IsPolar;
        public bool DesiredLight;
        public string PhaseLabel = "";
        public string PolarKind = "";
        public string ErrorText = "";
        public readonly List<LightSpan> Spans = new List<LightSpan>();
        public readonly List<TimelineMarker> Markers = new List<TimelineMarker>();
        public bool NextKnown;
        public DateTime? NextAt;
        public bool NextIsLight;
        public bool NextIsTomorrow;
        public string NextKind = "";
        public bool NextIsPolarBoundary;
    }

    internal static class TimeText
    {
        public static DateTime RoundMinute(DateTime time)
        {
            DateTime baseTime = new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, 0);
            return time.Second >= 30 ? baseTime.AddMinutes(1) : baseTime;
        }

        public static string FormatMinutes(int minutes)
        {
            if (minutes < 0) minutes = 0;
            minutes = minutes % 1440;
            return (minutes / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                   (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public static string FormatCountdown(TimeSpan span)
        {
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            int totalHours = (int)span.TotalHours;
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", totalHours, span.Minutes, span.Seconds);
        }
    }
}
