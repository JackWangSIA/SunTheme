using System;

namespace SunTheme
{
    /// <summary>
    /// NOAA solar position equations (the same approach as NOAA's solar calculator spreadsheet).
    /// All times are local wall-clock times for the supplied time zone.
    /// </summary>
    internal static class SolarCalc
    {
        private const double OfficialZenith = 90.833; // sun centre at apparent horizon, with refraction

        public static SolarDay Compute(DateTime date, double latitude, double longitude, TimeZoneInfo zone)
        {
            DateTime day = date.Date;
            DateTime localNoon = DateTime.SpecifyKind(day.AddHours(12), DateTimeKind.Unspecified);
            DateTime utcNoon = TimeZoneInfo.ConvertTimeToUtc(localNoon, zone);
            double julianDay = utcNoon.ToOADate() + 2415018.5;
            double t = (julianDay - 2451545.0) / 36525.0;

            // Geometric mean longitude and anomaly of the sun.
            double l0 = Normalize(280.46646 + t * (36000.76983 + t * 0.0003032));
            double m = 357.52911 + t * (35999.05029 - 0.0001537 * t);
            double mRad = Rad(Normalize(m));
            double l0Rad = Rad(l0);
            double eccentricity = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);

            // Equation of the sun's centre.
            double c = Math.Sin(mRad) * (1.914602 - t * (0.004817 + 0.000014 * t)) +
                       Math.Sin(2 * mRad) * (0.019993 - 0.000101 * t) +
                       Math.Sin(3 * mRad) * 0.000289;
            double trueLongitude = l0 + c;

            // Apparent longitude and obliquity.
            double omega = 125.04 - 1934.136 * t;
            double apparentLongitude = trueLongitude - 0.00569 - 0.00478 * Math.Sin(Rad(omega));
            double meanObliquity = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
            double correctedObliquity = meanObliquity + 0.00256 * Math.Cos(Rad(omega));
            double declination = Deg(Math.Asin(Math.Sin(Rad(correctedObliquity)) * Math.Sin(Rad(apparentLongitude))));

            // Equation of time, in minutes.
            double y = Math.Tan(Rad(correctedObliquity / 2.0));
            y = y * y;
            double equationOfTime = 4.0 * Deg(
                y * Math.Sin(2 * l0Rad) -
                2 * eccentricity * Math.Sin(mRad) +
                4 * eccentricity * y * Math.Sin(mRad) * Math.Cos(2 * l0Rad) -
                0.5 * y * y * Math.Sin(4 * l0Rad) -
                1.25 * eccentricity * eccentricity * Math.Sin(2 * mRad));

            double latitudeRad = Rad(latitude);
            double declinationRad = Rad(declination);
            double cosHourAngle = (Math.Cos(Rad(OfficialZenith)) /
                                   (Math.Cos(latitudeRad) * Math.Cos(declinationRad))) -
                                  Math.Tan(latitudeRad) * Math.Tan(declinationRad);

            double zoneMinutes = zone.GetUtcOffset(localNoon).TotalMinutes;
            double solarNoonMinutes = 720.0 - 4.0 * longitude - equationOfTime + zoneMinutes;
            SolarDay result = new SolarDay();
            result.Date = day;
            result.SolarNoon = day.AddMinutes(solarNoonMinutes);

            if (double.IsNaN(cosHourAngle) || cosHourAngle >= 1.0)
            {
                result.PolarNight = true;
            }
            else if (cosHourAngle <= -1.0)
            {
                result.PolarDay = true;
            }
            else
            {
                double hourAngle = Deg(Math.Acos(cosHourAngle));
                result.Sunrise = day.AddMinutes(solarNoonMinutes - 4.0 * hourAngle);
                result.Sunset = day.AddMinutes(solarNoonMinutes + 4.0 * hourAngle);
            }
            return result;
        }

        public static ScheduleInfo Evaluate(DateTime now, double latitude, double longitude)
        {
            return Evaluate(now, latitude, longitude, TimeZoneInfo.Local);
        }

        /// <summary>Decides whether the current moment should be light, and which boundary comes next.</summary>
        public static ScheduleInfo Evaluate(DateTime now, double latitude, double longitude, TimeZoneInfo zone)
        {
            SolarDay today = Compute(now.Date, latitude, longitude, zone);
            SolarDay tomorrow = Compute(now.Date.AddDays(1), latitude, longitude, zone);
            ScheduleInfo info = new ScheduleInfo();
            info.Today = today;
            info.Tomorrow = tomorrow;

            if (today.PolarDay)
            {
                info.DesiredLight = true;
                info.PhaseLabel = "极昼";
                info.NextKnown = false;
                info.NextKind = "极昼";
                return info;
            }
            if (today.PolarNight)
            {
                info.DesiredLight = false;
                info.PhaseLabel = "极夜";
                info.NextKnown = false;
                info.NextKind = "极夜";
                return info;
            }

            if (now < today.Sunrise.Value)
            {
                info.DesiredLight = false;
                info.PhaseLabel = "夜晚";
                info.NextKnown = true;
                info.NextAt = today.Sunrise.Value;
                info.NextIsLight = true;
                info.NextKind = "日出";
                info.NextIsTomorrow = false;
            }
            else if (now < today.Sunset.Value)
            {
                info.DesiredLight = true;
                info.PhaseLabel = "白天";
                info.NextKnown = true;
                info.NextAt = today.Sunset.Value;
                info.NextIsLight = false;
                info.NextKind = "日落";
                info.NextIsTomorrow = false;
            }
            else
            {
                info.DesiredLight = false;
                info.PhaseLabel = "夜晚";
                info.NextKnown = true;
                info.NextIsTomorrow = true;
                info.NextIsLight = tomorrow.PolarNight ? false : true;
                if (tomorrow.IsNormal)
                {
                    info.NextAt = tomorrow.Sunrise.Value;
                    info.NextKind = "日出";
                }
                else if (tomorrow.PolarDay)
                {
                    info.NextAt = tomorrow.Date;
                    info.NextKind = "极昼";
                    info.NextIsLight = true;
                }
                else
                {
                    info.NextAt = tomorrow.Date;
                    info.NextKind = "极夜";
                    info.NextIsLight = false;
                }
            }
            return info;
        }

        private static double Normalize(double degrees)
        {
            double result = degrees % 360.0;
            if (result < 0) result += 360.0;
            return result;
        }

        private static double Rad(double degrees) { return degrees * Math.PI / 180.0; }
        private static double Deg(double radians) { return radians * 180.0 / Math.PI; }
    }
}
