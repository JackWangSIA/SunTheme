using System;
using System.Globalization;

namespace SunTheme
{
    /// <summary>Builds the timeline preview / next-transition data for both scheduling modes.</summary>
    internal static class PlanBuilder
    {
        public static PlanPreview Build(DateTime now, SunThemeState draft, UiLanguage language = UiLanguage.Chinese)
        {
            if (draft == null) return null;
            if (draft.Mode == SunThemeMode.Custom) return Custom(now, draft.LightStartMinutes, draft.LightEndMinutes, language);
            if (!draft.HasLocation) return null;
            return Solar(now, draft.Latitude, draft.Longitude, language);
        }

        public static PlanPreview Solar(DateTime now, double latitude, double longitude, UiLanguage language = UiLanguage.Chinese)
        {
            bool en = language == UiLanguage.English;
            ScheduleInfo info = SolarCalc.Evaluate(now, latitude, longitude);
            PlanPreview plan = new PlanPreview();
            plan.IsSolar = true;
            plan.DesiredLight = info.DesiredLight;
            plan.PhaseLabel = en ? SolarPhaseEnglish(info.PhaseLabel) : info.PhaseLabel;
            plan.NextKnown = info.NextKnown;
            plan.NextAt = info.NextAt;
            plan.NextIsLight = info.NextIsLight;
            plan.NextIsTomorrow = info.NextIsTomorrow;
            plan.NextIsPolarBoundary = info.NextKind == "极昼" || info.NextKind == "极夜";
            plan.NextKind = en ? SolarEventEnglish(info.NextKind) : info.NextKind;

            DateTime date = info.Today.Date;
            if (info.Today.IsNormal)
            {
                DateTime sunrise = info.Today.Sunrise.Value;
                DateTime sunset = info.Today.Sunset.Value;
                float fSun = Clamp01((float)((sunrise - date).TotalMinutes / 1440.0));
                float fSet = Clamp01((float)((sunset - date).TotalMinutes / 1440.0));
                plan.Spans.Add(new LightSpan(fSun, fSet));
                plan.Markers.Add(new TimelineMarker
                {
                    At = fSun,
                    Label = (en ? "Sunrise " : "日出 ") + TimeText.RoundMinute(sunrise).ToString("HH:mm", CultureInfo.InvariantCulture),
                    Kind = 0
                });
                plan.Markers.Add(new TimelineMarker
                {
                    At = fSet,
                    Label = (en ? "Sunset " : "日落 ") + TimeText.RoundMinute(sunset).ToString("HH:mm", CultureInfo.InvariantCulture),
                    Kind = 1
                });
            }
            else if (info.Today.PolarDay)
            {
                plan.IsPolar = true;
                plan.PolarKind = en ? "Polar day" : "极昼";
                plan.Spans.Add(new LightSpan(0f, 1f));
            }
            else
            {
                plan.IsPolar = true;
                plan.PolarKind = en ? "Polar night" : "极夜";
            }
            return plan;
        }

        private static string SolarPhaseEnglish(string zh)
        {
            if (zh == "白天") return "Daytime";
            if (zh == "夜晚") return "Night";
            if (zh == "极昼") return "Polar day";
            if (zh == "极夜") return "Polar night";
            return zh;
        }

        private static string SolarEventEnglish(string zh)
        {
            if (zh == "日出") return "Sunrise";
            if (zh == "日落") return "Sunset";
            if (zh == "极昼") return "Polar day";
            if (zh == "极夜") return "Polar night";
            return zh;
        }

        public static PlanPreview Custom(DateTime now, int startMinutes, int endMinutes, UiLanguage language = UiLanguage.Chinese)
        {
            bool en = language == UiLanguage.English;
            PlanPreview plan = new PlanPreview();
            plan.IsSolar = false;
            startMinutes = ((startMinutes % 1440) + 1440) % 1440;
            endMinutes = ((endMinutes % 1440) + 1440) % 1440;

            if (startMinutes == endMinutes)
            {
                plan.Valid = false;
                plan.ErrorText = en ? "Start and end cannot be the same" : "开始与结束时间不能相同";
                plan.PhaseLabel = "";
                plan.DesiredLight = false;
                plan.NextKnown = false;
                return plan;
            }

            int nowMinutes = now.Hour * 60 + now.Minute;
            bool light;
            if (startMinutes < endMinutes)
                light = nowMinutes >= startMinutes && nowMinutes < endMinutes;
            else
                light = nowMinutes >= startMinutes || nowMinutes < endMinutes;
            plan.DesiredLight = light;
            plan.PhaseLabel = en ? (light ? "Light hours" : "Dark hours") : (light ? "浅色时段" : "深色时段");

            float fs = startMinutes / 1440f;
            float fe = endMinutes / 1440f;
            if (startMinutes < endMinutes)
            {
                plan.Spans.Add(new LightSpan(fs, fe));
            }
            else
            {
                plan.Spans.Add(new LightSpan(0f, fe));
                plan.Spans.Add(new LightSpan(fs, 1f));
            }

            plan.Markers.Add(new TimelineMarker
            {
                At = fs,
                Label = (en ? "Light " : "浅色 ") + TimeText.FormatMinutes(startMinutes),
                Kind = 0
            });
            plan.Markers.Add(new TimelineMarker
            {
                At = fe,
                Label = (en ? "Dark " : "深色 ") + TimeText.FormatMinutes(endMinutes),
                Kind = 1
            });

            DateTime? best = null;
            bool bestLight = false;
            for (int dayOffset = 0; dayOffset <= 1; dayOffset++)
            {
                DateTime day = now.Date.AddDays(dayOffset);
                for (int k = 0; k < 2; k++)
                {
                    int minute = k == 0 ? startMinutes : endMinutes;
                    DateTime candidate = day.AddMinutes(minute);
                    if (candidate <= now) continue;
                    if (!best.HasValue || candidate < best.Value)
                    {
                        best = candidate;
                        bestLight = k == 0;
                    }
                }
            }
            if (best.HasValue)
            {
                plan.NextKnown = true;
                plan.NextAt = best.Value;
                plan.NextIsLight = bestLight;
                plan.NextIsTomorrow = best.Value.Date > now.Date;
                plan.NextKind = en ? (bestLight ? "Light starts" : "Dark starts") : (bestLight ? "浅色开始" : "深色开始");
            }
            return plan;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
