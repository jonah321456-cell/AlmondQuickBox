using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace AlmondQuickBox
{
    public class SolarTimes
    {
        public DateTime Sunrise { get; set; }
        public DateTime Sunset { get; set; }
        public bool IsDaytimeNow { get; set; }
        public string SummaryText { get; set; }
    }

    public static class SolarCalculator
    {
        public static readonly List<CityPreset> ChinaCities = new List<CityPreset>
        {
            new CityPreset("北京", 39.9042, 116.4074),
            new CityPreset("上海", 31.2304, 121.4737),
            new CityPreset("广州", 23.1291, 113.2644),
            new CityPreset("深圳", 22.5431, 114.0579),
            new CityPreset("杭州", 30.2741, 120.1551),
            new CityPreset("南京", 32.0603, 118.7969),
            new CityPreset("成都", 30.5728, 104.0668),
            new CityPreset("重庆", 29.5630, 106.5516),
            new CityPreset("武汉", 30.5928, 114.3055),
            new CityPreset("西安", 34.3416, 108.9398),
            new CityPreset("天津", 39.0842, 117.2009),
            new CityPreset("苏州", 31.2989, 120.5853),
            new CityPreset("长沙", 28.2282, 112.9388),
            new CityPreset("青岛", 36.0671, 120.3826),
            new CityPreset("济南", 36.6512, 117.1201),
            new CityPreset("郑州", 34.7466, 113.6254),
            new CityPreset("合肥", 31.8206, 117.2272),
            new CityPreset("福州", 26.0745, 119.2965),
            new CityPreset("厦门", 24.4798, 118.0894),
            new CityPreset("宁波", 29.8683, 121.5440),
            new CityPreset("无锡", 31.4912, 120.3119),
            new CityPreset("哈尔滨", 45.8038, 126.5349),
            new CityPreset("长春", 43.8171, 125.3235),
            new CityPreset("沈阳", 41.8057, 123.4315),
            new CityPreset("大连", 38.9140, 121.6147),
            new CityPreset("石家庄", 38.0428, 114.5149),
            new CityPreset("太原", 37.8706, 112.5489),
            new CityPreset("南昌", 28.6829, 115.8582),
            new CityPreset("昆明", 24.8801, 102.8329),
            new CityPreset("贵阳", 26.6470, 106.6302),
            new CityPreset("南宁", 22.8170, 108.3665),
            new CityPreset("海口", 20.0440, 110.1999),
            new CityPreset("兰州", 36.0611, 103.8343),
            new CityPreset("乌鲁木齐", 43.8256, 87.6168),
            new CityPreset("拉萨", 29.6500, 91.1000),
            new CityPreset("香港", 22.3193, 114.1694),
            new CityPreset("台北", 25.0330, 121.5654)
        };

        /// <summary>
        /// NOAA astronomical sunrise and sunset calculation (accurate to ~1 minute offline).
        /// </summary>
        public static SolarTimes Calculate(DateTime localNow, double latitude, double longitude)
        {
            double tzHours = TimeZoneInfo.Local.GetUtcOffset(localNow).TotalHours;
            DateTime localDate = localNow.Date;
            DateTime utcNoon = new DateTime(localDate.Year, localDate.Month, localDate.Day, 12, 0, 0, DateTimeKind.Utc)
                .AddHours(-tzHours);

            double jd = (utcNoon - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays + 2440587.5;
            double t = (jd - 2451545.0) / 36525.0;

            double l0 = NormalizeDegrees(280.46646 + t * (36000.76983 + t * 0.0003032));
            double m = 357.52911 + t * (35999.05029 - 0.0001537 * t);
            double e = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);

            double mRad = DegToRad(m);
            double c = Math.Sin(mRad) * (1.914602 - t * (0.004817 + 0.000014 * t))
                     + Math.Sin(2.0 * mRad) * (0.019993 - 0.000101 * t)
                     + Math.Sin(3.0 * mRad) * 0.000289;

            double trueLong = l0 + c;
            double omega = 125.04 - 1934.136 * t;
            double lambda = trueLong - 0.00569 - 0.00478 * Math.Sin(DegToRad(omega));

            double obliq0 = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
            double obliqCorr = obliq0 + 0.00256 * Math.Cos(DegToRad(omega));

            double declRad = Math.Asin(Math.Sin(DegToRad(obliqCorr)) * Math.Sin(DegToRad(lambda)));
            double y = Math.Tan(DegToRad(obliqCorr / 2.0));
            y = y * y;

            double l0Rad = DegToRad(l0);
            double eqTime = 4.0 * RadToDeg(
                y * Math.Sin(2.0 * l0Rad)
                - 2.0 * e * Math.Sin(mRad)
                + 4.0 * e * y * Math.Sin(mRad) * Math.Cos(2.0 * l0Rad)
                - 0.5 * y * y * Math.Sin(4.0 * l0Rad)
                - 1.25 * e * e * Math.Sin(2.0 * mRad)
            );

            double latRad = DegToRad(latitude);
            double cosHa = (Math.Cos(DegToRad(90.833)) / (Math.Cos(latRad) * Math.Cos(declRad)))
                         - Math.Tan(latRad) * Math.Tan(declRad);

            if (cosHa > 1.0) cosHa = 1.0;
            if (cosHa < -1.0) cosHa = -1.0;

            double haDeg = RadToDeg(Math.Acos(cosHa));
            double solarNoonMin = 720.0 - 4.0 * longitude - eqTime + tzHours * 60.0;
            double sunriseMin = solarNoonMin - haDeg * 4.0;
            double sunsetMin = solarNoonMin + haDeg * 4.0;

            DateTime sunrise = localDate.AddMinutes(sunriseMin);
            DateTime sunset = localDate.AddMinutes(sunsetMin);
            bool isDay = localNow >= sunrise && localNow < sunset;

            return new SolarTimes
            {
                Sunrise = sunrise,
                Sunset = sunset,
                IsDaytimeNow = isDay,
                SummaryText = string.Format("日出 {0:HH:mm} · 日落 {1:HH:mm}", sunrise, sunset)
            };
        }

        public static bool IsDaytimeByConfig(AppConfig cfg, DateTime localNow, out string scheduleInfo)
        {
            ThemeScheduleMode mode = (ThemeScheduleMode)cfg.ThemeMode;
            if (mode == ThemeScheduleMode.AlwaysDay)
            {
                scheduleInfo = "已锁定 · 画廊暖白";
                return true;
            }
            if (mode == ThemeScheduleMode.AlwaysNight)
            {
                scheduleInfo = "已锁定 · 深青釉";
                return false;
            }
            if (mode == ThemeScheduleMode.FixedTime)
            {
                TimeSpan dayStart = ParseTimeOrDefault(cfg.FixedDayStart, new TimeSpan(7, 0, 0));
                TimeSpan nightStart = ParseTimeOrDefault(cfg.FixedNightStart, new TimeSpan(19, 0, 0));
                TimeSpan cur = localNow.TimeOfDay;
                bool isDay;
                if (dayStart < nightStart)
                    isDay = cur >= dayStart && cur < nightStart;
                else
                    isDay = cur >= dayStart || cur < nightStart;

                scheduleInfo = string.Format("定时 {0:hh\\:mm}–{1:hh\\:mm}", dayStart, nightStart);
                return isDay;
            }

            SolarTimes solar = Calculate(localNow, cfg.Latitude, cfg.Longitude);
            scheduleInfo = string.Format("{0} · {1}", cfg.CityName, solar.SummaryText);
            return solar.IsDaytimeNow;
        }

        public static TimeSpan ParseTimeOrDefault(string hhmm, TimeSpan fallback)
        {
            TimeSpan ts;
            if (!string.IsNullOrWhiteSpace(hhmm) && TimeSpan.TryParse(hhmm.Trim(), out ts))
            {
                if (ts.TotalHours >= 0 && ts.TotalHours < 24)
                    return ts;
            }
            return fallback;
        }

        /// <summary>
        /// Attempts optional IP geolocation (no API key needed) with a short timeout.
        /// Returns null on failure or offline environment.
        /// </summary>
        public static CityPreset TryAutoDetectLocation()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
            }
            catch { }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://ip-api.com/json/?lang=zh-CN&fields=status,city,regionName,lat,lon");
                req.Timeout = 4000;
                req.ReadWriteTimeout = 4000;
                req.UserAgent = "AlmondQuickBox/1.0";

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (System.IO.Stream stream = resp.GetResponseStream())
                using (System.IO.StreamReader reader = new System.IO.StreamReader(stream, Encoding.UTF8))
                {
                    string json = reader.ReadToEnd();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> dict = ser.Deserialize<Dictionary<string, object>>(json);
                    if (dict != null && dict.ContainsKey("status") && Convert.ToString(dict["status"]) == "success")
                    {
                        double lat = Convert.ToDouble(dict["lat"]);
                        double lon = Convert.ToDouble(dict["lon"]);
                        string city = dict.ContainsKey("city") ? Convert.ToString(dict["city"]) : "";
                        if (string.IsNullOrWhiteSpace(city) && dict.ContainsKey("regionName"))
                            city = Convert.ToString(dict["regionName"]);
                        if (string.IsNullOrWhiteSpace(city))
                            city = "当前位置";
                        return new CityPreset(city, Math.Round(lat, 4), Math.Round(lon, 4));
                    }
                }
            }
            catch
            {
                // Offline or blocked - caller handles gracefully
            }

            return null;
        }

        private static double DegToRad(double deg) { return deg * Math.PI / 180.0; }
        private static double RadToDeg(double rad) { return rad * 180.0 / Math.PI; }
        private static double NormalizeDegrees(double deg)
        {
            double r = deg % 360.0;
            return r < 0 ? r + 360.0 : r;
        }
    }
}
