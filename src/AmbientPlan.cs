using System;

namespace SunTheme
{
    /// <summary>One instant's desired all-display state from the sunrise/sunset rhythm table.</summary>
    internal sealed class AmbientTarget
    {
        public string Phase = "";
        public double BrightnessPercent = 60.0;
        public int Kelvin = 6500;
        public bool NightLightOn;
        public bool DesiredLight = true;
        public DateTime? Sunrise;
        public DateTime? Sunset;
        public bool PolarDay;
        public bool PolarNight;
        public bool ShortDay;
    }

    /// <summary>
    /// The all-display rhythm. R = local sunrise, S = local sunset. Every transition is a
    /// continuous linear interpolation between the values in the user's table:
    ///
    ///   day      R+60 .. S-90      60%              off (6500 K)   light
    ///   evening  S-90 .. S         60% -> 45%       off until S-60, then 6500 -> 5000 K   light
    ///   dusk     S .. S+60         45% -> 35%       5000 -> 3800 K  dark
    ///   night    S+60 .. R-60      35% (floor 30)   3800 K         dark
    ///   dawn     R-60 .. R         35% -> 50%       3800 -> 5200 K  dark
    ///   morning  R .. R+60         50% -> 60%       5200 -> 6500 K  light
    ///
    /// If daylight is shorter than 150 minutes the 60% day plateau and the full morning and
    /// evening ramps cannot fit; in that case the short-day fallback keeps every value
    /// continuous (50% -> 45% and 5200 K -> 5000 K across the brief daylight).
    /// </summary>
    internal static class AmbientPlanner
    {
        public const int TickMilliseconds = 8000;
        public const int ContrastPercent = 75;
        public const double MinBrightnessPercent = 30.0;
        public const double MaxBrightnessPercent = 60.0;
        public const int NeutralKelvin = 6500;
        public const int NightKelvin = 3800;
        public const int DawnSunriseKelvin = 5200;
        public const int EveningSunsetKelvin = 5000;
        public const int MinimumRecommendedKelvin = 3000;

        public static AmbientTarget Evaluate(DateTime now, double latitude, double longitude)
        {
            return Evaluate(now, latitude, longitude, TimeZoneInfo.Local);
        }

        public static AmbientTarget Evaluate(DateTime now, double latitude, double longitude, TimeZoneInfo zone)
        {
            SolarDay day = SolarCalc.Compute(now.Date, latitude, longitude, zone);
            AmbientTarget target = new AmbientTarget();

            if (day.PolarDay)
            {
                target.Phase = "polar-day";
                target.PolarDay = true;
                target.BrightnessPercent = MaxBrightnessPercent;
                target.Kelvin = NeutralKelvin;
                target.NightLightOn = false;
                target.DesiredLight = true;
                return target;
            }
            if (day.PolarNight)
            {
                target.Phase = "polar-night";
                target.PolarNight = true;
                target.BrightnessPercent = 35.0;
                target.Kelvin = NightKelvin;
                target.NightLightOn = true;
                target.DesiredLight = false;
                return target;
            }

            DateTime rise = day.Sunrise.Value;
            DateTime set = day.Sunset.Value;
            target.Sunrise = rise;
            target.Sunset = set;
            target.DesiredLight = now >= rise && now < set;

            double brightness;
            double kelvin;

            if (now < rise.AddMinutes(-60) || now >= set.AddMinutes(60))
            {
                target.Phase = "night";
                brightness = 35.0;
                kelvin = NightKelvin;
            }
            else if (now < rise)
            {
                target.Phase = "dawn";
                double t = Progress(now, rise.AddMinutes(-60), rise);
                brightness = 35.0 + 15.0 * t;
                kelvin = NightKelvin + (DawnSunriseKelvin - NightKelvin) * t;
            }
            else if (now < rise.AddMinutes(60) && now < set)
            {
                if (set - rise < TimeSpan.FromMinutes(150))
                {
                    // Short-day fallback: sunrise and morning can collide with the evening ramp.
                    target.Phase = "short-day";
                    target.ShortDay = true;
                    double t = Progress(now, rise, set);
                    brightness = 50.0 - 5.0 * t;
                    kelvin = DawnSunriseKelvin - (DawnSunriseKelvin - EveningSunsetKelvin) * t;
                }
                else
                {
                    target.Phase = "morning";
                    double t = Progress(now, rise, rise.AddMinutes(60));
                    brightness = 50.0 + 10.0 * t;
                    kelvin = DawnSunriseKelvin + (NeutralKelvin - DawnSunriseKelvin) * t;
                }
            }
            else if (set - rise < TimeSpan.FromMinutes(150) && now >= rise && now < set)
            {
                target.Phase = "short-day";
                target.ShortDay = true;
                double t = Progress(now, rise, set);
                brightness = 50.0 - 5.0 * t;
                kelvin = DawnSunriseKelvin - (DawnSunriseKelvin - EveningSunsetKelvin) * t;
            }
            else if (now < set.AddMinutes(-90))
            {
                target.Phase = "day";
                brightness = 60.0;
                kelvin = NeutralKelvin;
            }
            else if (now < set)
            {
                target.Phase = "evening";
                double t = Progress(now, set.AddMinutes(-90), set);
                brightness = 60.0 - 15.0 * t;
                if (now < set.AddMinutes(-60))
                    kelvin = NeutralKelvin;
                else
                {
                    double warm = Progress(now, set.AddMinutes(-60), set);
                    kelvin = NeutralKelvin + (EveningSunsetKelvin - NeutralKelvin) * warm;
                }
            }
            else
            {
                target.Phase = "dusk";
                double t = Progress(now, set, set.AddMinutes(60));
                brightness = 45.0 - 10.0 * t;
                kelvin = EveningSunsetKelvin + (NightKelvin - EveningSunsetKelvin) * t;
            }

            if (brightness < MinBrightnessPercent) brightness = MinBrightnessPercent;
            if (brightness > MaxBrightnessPercent) brightness = MaxBrightnessPercent;
            target.BrightnessPercent = brightness;
            int rounded = (int)Math.Round(kelvin, MidpointRounding.AwayFromZero);
            if (rounded < NightKelvin) rounded = NightKelvin;
            if (rounded > NeutralKelvin) rounded = NeutralKelvin;
            target.Kelvin = rounded;
            target.NightLightOn = rounded < NeutralKelvin;
            return target;
        }

        private static double Progress(DateTime now, DateTime from, DateTime to)
        {
            if (to <= from) return now >= to ? 1.0 : 0.0;
            double t = (now - from).TotalMilliseconds / (to - from).TotalMilliseconds;
            if (t < 0.0) return 0.0;
            if (t > 1.0) return 1.0;
            return t;
        }
    }
}
