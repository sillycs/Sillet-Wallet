// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sillet.App.Services
{
    public sealed class ThemeDefinition
    {
        public ThemeDefinition(string key, string name, IDictionary<string, string> colors, string[] palette)
        {
            Key = key;
            Name = name;
            Colors = colors;
            Palette = palette;
        }

        public string Key { get; }
        public bool MobileOnly { get; set; }
        public int Month { get; set; }
        public string Backdrop { get; set; }
        public int FirstDay { get; set; }
        public int LastDay { get; set; }
        public bool Forced { get; set; }
        public bool IsSeasonal => Month != 0;
        public string Name { get; }
        public IDictionary<string, string> Colors { get; }
        public string[] Palette { get; }
        public string Background => Colors["BgBrush"];
        public string Surface => Colors["SurfaceBrush"];
        public string Accent => Colors["AccentBrush"];
        public string Text => Colors["TextBrush"];
    }

    public static class ThemeCatalog
    {
        public const string DefaultKey = "dark";

        private static readonly string[] Keys =
        {
            "BgBrush", "SurfaceBrush", "SurfaceAltBrush", "SurfacePressedBrush", "BorderSubtleBrush", "BorderStrongBrush",
            "TextBrush", "TextSecondaryBrush", "TextTertiaryBrush",
            "AccentBrush", "AccentHoverBrush", "AccentSoftBrush", "OnAccentBrush",
            "PositiveBrush", "PositiveSoftBrush", "NegativeBrush", "NegativeSoftBrush", "WarningBrush", "WarningSoftBrush",
            "ToastBrush", "OnToastBrush", "HoverOverlayBrush",
        };

        public static readonly IReadOnlyList<ThemeDefinition> All = new[]
        {
            Build("dark", "Dark", new[]
            {
                "#050506", "#131316", "#1B1B20", "#25252B", "#1B1B20", "#33333B",
                "#F4F4F5", "#8C8C96", "#56565F",
                "#F4F4F5", "#FFFFFF", "#1C1C20", "#09090B",
                "#3DD68C", "#0E2419", "#F2555A", "#2A1114", "#E2B464", "#1F190D",
                "#F4F4F5", "#09090B", "#FFFFFF",
            }, new[] { "#F4F4F5", "#B4B4BC", "#85858F", "#5F5F68", "#45454D", "#303036" }),

            Build("light", "Light", new[]
            {
                "#E9E9ED", "#FFFFFF", "#F3F3F6", "#E4E4E9", "#EDEDF1", "#C8C8CF",
                "#111113", "#5E5E68", "#9B9BA4",
                "#111113", "#000000", "#EDEDF0", "#FFFFFF",
                "#12A150", "#E2F5E9", "#D93A3F", "#FCE7E7", "#B7791F", "#FBF0DC",
                "#111113", "#FFFFFF", "#000000",
            }, new[] { "#111113", "#3F3F46", "#6B6B74", "#9B9BA4", "#C3C3CA", "#DEDEE3" }),

            Build("binance", "Binance", new[]
            {
                "#07090B", "#181D22", "#21272E", "#2D343D", "#21272E", "#3A424D",
                "#EAECEF", "#848E9C", "#5E6673",
                "#FCD535", "#FFE066", "#2B2610", "#181A20",
                "#0ECB81", "#0B2A20", "#F6465D", "#2E1218", "#F0B90B", "#2A2208",
                "#EAECEF", "#0B0E11", "#FFFFFF",
            }, new[] { "#FCD535", "#F0B90B", "#B8890A", "#EAECEF", "#848E9C", "#2B3139" }),

            Build("litecoin", "Litecoin", new[]
            {
                "#060910", "#141B28", "#1C2636", "#263248", "#1C2636", "#33445E",
                "#EEF2F8", "#8E9BB0", "#5B677A",
                "#345D9D", "#4A74B8", "#16233A", "#FFFFFF",
                "#3DD68C", "#0E2419", "#F2555A", "#2A1114", "#E2B464", "#1F190D",
                "#EEF2F8", "#0A0E15", "#FFFFFF",
            }, new[] { "#BFBBBB", "#345D9D", "#4A74B8", "#EEF2F8", "#8E9BB0", "#212B3B" }),

            Build("telegram", "Telegram", new[]
            {
                "#0A111A", "#19242F", "#223040", "#2D3F54", "#223040", "#34475B",
                "#F5F7FA", "#7F91A4", "#566778",
                "#2AABEE", "#5BC0F2", "#143045", "#FFFFFF",
                "#5CC76B", "#12291A", "#F2555A", "#2A1418", "#E2B464", "#1F190D",
                "#F5F7FA", "#0E1621", "#FFFFFF",
            }, new[] { "#2AABEE", "#1D8BC4", "#17212B", "#F5F7FA", "#7F91A4", "#34475B" }, true),

            Build("halloween", "Halloween", new[]
            {
                "#0F0702", "#1F1106", "#2A190A", "#36210F", "#2A190A", "#4A2D12",
                "#FFF1E3", "#C9A27C", "#8A6A4A",
                "#F28C1E", "#FFA640", "#35200C", "#140A03",
                "#3DD68C", "#0E2419", "#F2555A", "#2C1115", "#F2C14E", "#2A210D",
                "#FFF1E3", "#140A03", "#FFFFFF",
            }, new[] { "#F28C1E", "#B35F0A", "#6B3A08", "#FFF1E3", "#C9A27C", "#2A190A" }, false, 10),

            Build("birthday", "Birthday", new[]
            {
                "#150B26", "#231539", "#2D1B49", "#38235A", "#2D1B49", "#4A2F73",
                "#FFF4FA", "#CDB4DD", "#8F78A8",
                "#FF5FA2", "#FF7DB5", "#3D1B3A", "#FFFFFF",
                "#3DD68C", "#0E2419", "#FF6B8A", "#3A1428", "#FFC857", "#2A210D",
                "#FFF4FA", "#150B26", "#FFFFFF",
            }, new[] { "#FF5FA2", "#9D4EDD", "#5A189A", "#FFF4FA", "#CDB4DD", "#2D1B49" }, false, 11, "logo", 1, 2, true),

            Build("chile", "Chile", new[]
            {
                "#071230", "#101F45", "#17295A", "#1F3470", "#17295A", "#2B418A",
                "#FFFFFF", "#A9B6DB", "#6F7FB0",
                "#D52B1E", "#EC4033", "#3A1B2A", "#FFFFFF",
                "#3DD68C", "#0E2419", "#FF6B5E", "#3A1418", "#E2B464", "#2A1F0D",
                "#FFFFFF", "#071230", "#FFFFFF",
            }, new[] { "#D52B1E", "#0039A6", "#FFFFFF", "#A9B6DB", "#17295A", "#071230" }, false, 11, "flag"),

            Build("christmas", "Christmas", new[]
            {
                "#120307", "#220A10", "#2C1018", "#381722", "#2C1018", "#4A1F2B",
                "#FBEFEF", "#C49A9F", "#8A5F66",
                "#D93A3F", "#EF5459", "#3A1118", "#FFFFFF",
                "#3DD68C", "#0E2419", "#FF6B6B", "#3A1418", "#E2B464", "#2A1F0D",
                "#FBEFEF", "#160408", "#FFFFFF",
            }, new[] { "#D93A3F", "#8F1D26", "#4F0F16", "#FBEFEF", "#C49A9F", "#2C1018" }, false, 12),

            Build("raton", "Raton", new[]
            {
                "#0E0C12", "#1F1C26", "#2A2633", "#352F40", "#2A2633", "#5A4878",
                "#F2EEF8", "#A69EB4", "#6C6479",
                "#6D45AA", "#7D54BE", "#2A2139", "#FFFFFF",
                "#3DD68C", "#0E2419", "#F2555A", "#2C1115", "#E2B464", "#1F190D",
                "#F2EEF8", "#141217", "#FFFFFF",
            }, new[] { "#9C74E3", "#6D45AA", "#4D3180", "#F2EEF8", "#A69EB4", "#3A3247" }),
        };

        public static bool Mobile { get; set; }

        public static string Preview { get; set; }

        public static IEnumerable<ThemeDefinition> Available
        {
            get
            {
                var forced = ForcedNow;
                if (forced != null) return new[] { forced };
                return All.Where(t => IsAvailable(t, DateTime.Now));
            }
        }

        public static bool IsAvailable(ThemeDefinition theme, DateTime now)
        {
            if (theme.MobileOnly && !Mobile) return false;
            if (theme.Month == 0) return true;
            if (theme.Month != now.Month) return false;
            return theme.FirstDay == 0 || (now.Day >= theme.FirstDay && now.Day <= theme.LastDay);
        }

        public static ThemeDefinition ForcedNow
        {
            get { return All.FirstOrDefault(t => t.Forced && IsAvailable(t, DateTime.Now)); }
        }

        public static ThemeDefinition Seasonal
        {
            get { return All.FirstOrDefault(t => t.IsSeasonal && !t.Forced && IsAvailable(t, DateTime.Now)); }
        }

        public static IDictionary<string, string> Adjusted(ThemeDefinition theme, bool translucent, int[] tone)
        {
            var colors = new Dictionary<string, string>(theme.Colors);
            if (tone != null) Tint(colors, tone[0], tone[1], tone[2]);
            if (translucent) MakeTranslucent(colors);
            return colors;
        }

        public static int AutoDim(ThemeDefinition theme, int[] tone)
        {
            if (tone == null || tone.Length < 5) return -1;
            var background = Encoded(theme.Colors["BgBrush"]);
            var text = Linear(Encoded(theme.Colors["TextSecondaryBrush"]));
            var darkTheme = Linear(background) < 0.3;
            var worst = (darkTheme ? tone[4] : tone[3]) / 255.0;
            for (int percent = 40; percent <= 95; percent++)
            {
                var layer = percent / 100.0;
                var mixed = Linear(layer * background + (1 - layer) * worst);
                var contrast = darkTheme ? (text + 0.05) / (mixed + 0.05) : (mixed + 0.05) / (text + 0.05);
                if (contrast >= 4.6) return percent;
            }
            return 95;
        }

        private static double Encoded(string hex)
        {
            var digits = hex.Substring(hex.Length - 6);
            var red = Convert.ToInt32(digits.Substring(0, 2), 16);
            var green = Convert.ToInt32(digits.Substring(2, 2), 16);
            var blue = Convert.ToInt32(digits.Substring(4, 2), 16);
            var luminance = 0.2126 * Linear(red / 255.0) + 0.7152 * Linear(green / 255.0) + 0.0722 * Linear(blue / 255.0);
            return luminance <= 0.0031308 ? luminance * 12.92 : 1.055 * Math.Pow(luminance, 1 / 2.4) - 0.055;
        }

        private static double Linear(double value)
        {
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        private static readonly string[] tintedKeys = { "BgBrush", "SurfaceBrush", "SurfaceAltBrush", "SurfacePressedBrush", "BorderSubtleBrush", "BorderStrongBrush" };

        private static void Tint(IDictionary<string, string> colors, int red, int green, int blue)
        {
            double hue, saturation, lightness;
            ToHsl(red, green, blue, out hue, out saturation, out lightness);
            saturation = Math.Min(saturation, 0.55);
            foreach (var key in tintedKeys)
            {
                string hex;
                if (!colors.TryGetValue(key, out hex) || hex.Length != 7) continue;
                var baseRed = Convert.ToInt32(hex.Substring(1, 2), 16);
                var baseGreen = Convert.ToInt32(hex.Substring(3, 2), 16);
                var baseBlue = Convert.ToInt32(hex.Substring(5, 2), 16);
                double baseHue, baseSaturation, baseLightness;
                ToHsl(baseRed, baseGreen, baseBlue, out baseHue, out baseSaturation, out baseLightness);
                int newRed, newGreen, newBlue;
                FromHsl(hue, Math.Max(saturation * 0.6, baseSaturation), baseLightness, out newRed, out newGreen, out newBlue);
                colors[key] = "#" + newRed.ToString("X2") + newGreen.ToString("X2") + newBlue.ToString("X2");
            }
        }

        private static void MakeTranslucent(IDictionary<string, string> colors)
        {
            SetAlpha(colors, "SurfaceBrush", 0xCC);
            SetAlpha(colors, "SurfaceAltBrush", 0xD2);
            SetAlpha(colors, "SurfacePressedBrush", 0xD8);
        }

        private static void SetAlpha(IDictionary<string, string> colors, string key, int alpha)
        {
            string hex;
            if (!colors.TryGetValue(key, out hex) || hex.Length != 7) return;
            colors[key] = "#" + alpha.ToString("X2") + hex.Substring(1);
        }

        private static void ToHsl(int red, int green, int blue, out double hue, out double saturation, out double lightness)
        {
            double r = red / 255.0, g = green / 255.0, b = blue / 255.0;
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            lightness = (max + min) / 2;
            hue = 0;
            saturation = 0;
            var delta = max - min;
            if (delta < 1e-9) return;
            saturation = lightness > 0.5 ? delta / (2 - max - min) : delta / (max + min);
            if (max == r) hue = (g - b) / delta + (g < b ? 6 : 0);
            else if (max == g) hue = (b - r) / delta + 2;
            else hue = (r - g) / delta + 4;
            hue /= 6;
        }

        private static void FromHsl(double hue, double saturation, double lightness, out int red, out int green, out int blue)
        {
            if (saturation < 1e-9)
            {
                red = green = blue = (int)Math.Round(lightness * 255);
                return;
            }
            var q = lightness < 0.5 ? lightness * (1 + saturation) : lightness + saturation - lightness * saturation;
            var p = 2 * lightness - q;
            red = (int)Math.Round(HueToChannel(p, q, hue + 1.0 / 3) * 255);
            green = (int)Math.Round(HueToChannel(p, q, hue) * 255);
            blue = (int)Math.Round(HueToChannel(p, q, hue - 1.0 / 3) * 255);
        }

        private static double HueToChannel(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }

        public static ThemeDefinition Find(string key)
        {
            if (string.Equals(key, "midnight", StringComparison.OrdinalIgnoreCase)) key = "binance";
            if (string.Equals(key, "aurora", StringComparison.OrdinalIgnoreCase)) key = "telegram";
            return All.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));
        }

        public static ThemeDefinition Get(string key)
        {
            if (Preview != null)
            {
                var previewed = Find(Preview);
                if (previewed != null) return previewed;
            }
            var forced = ForcedNow;
            if (forced != null) return forced;
            var found = Find(key);
            if (found == null || !IsAvailable(found, DateTime.Now)) return Find(DefaultKey);
            return found;
        }

        private static ThemeDefinition Build(string key, string name, string[] values, string[] palette, bool mobileOnly = false, int month = 0, string backdrop = null, int firstDay = 0, int lastDay = 0, bool forced = false)
        {
            if (values.Length != Keys.Length) throw new ArgumentException("Theme " + key + " has the wrong number of colors");
            var colors = new Dictionary<string, string>();
            for (int i = 0; i < Keys.Length; i++) colors[Keys[i]] = values[i];
            return new ThemeDefinition(key, name, colors, palette) { MobileOnly = mobileOnly, Month = month, Backdrop = backdrop, FirstDay = firstDay, LastDay = lastDay, Forced = forced };
        }
    }
}
