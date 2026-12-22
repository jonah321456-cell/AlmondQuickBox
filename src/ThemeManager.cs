using System;
using System.Windows.Media;

namespace AlmondQuickBox
{
    public class AlmondPalette
    {
        public bool IsDark { get; set; }
        public string ModeLabel { get; set; }
        public string ModeBadge { get; set; }

        public Brush PanelTint { get; set; }
        public Brush PanelBorder { get; set; }
        public Brush PullTabBg { get; set; }
        public Brush PullTabHoverBg { get; set; }
        public Brush PullTabBorder { get; set; }

        public Brush TextPrimary { get; set; }
        public Brush TextSecondary { get; set; }
        public Brush SectionHeader { get; set; }

        public Brush PillBg { get; set; }
        public Brush PillHoverBg { get; set; }
        public Brush PillBorder { get; set; }
        public Brush PillActiveBg { get; set; }
        public Brush PillActiveText { get; set; }

        public Brush TileBg { get; set; }
        public Brush TileHoverBg { get; set; }
        public Brush TileBorder { get; set; }
        public Brush DropHighlightBg { get; set; }
        public Brush DropHighlightBorder { get; set; }

        public Brush Divider { get; set; }
        public Brush SearchBg { get; set; }
        public Brush SearchBorder { get; set; }
        public Brush FooterBg { get; set; }
        public Brush ScrollThumb { get; set; }

        public Brush DialogBg { get; set; }
        public Brush DialogCardBg { get; set; }
        public Brush DialogInputBg { get; set; }
        public Brush AccentButtonBg { get; set; }
        public Brush AccentButtonText { get; set; }
    }

    public static class ThemeManager
    {
        public static readonly FontFamily SerifFont = new FontFamily("Georgia, Cambria, Microsoft YaHei UI");
        public static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        public static AlmondPalette CreateGalleryIvory()
        {
            return new AlmondPalette
            {
                IsDark = false,
                ModeLabel = "画廊暖白",
                ModeBadge = "☀ 画廊白",

                PanelTint = MakeBrush(206, 246, 241, 230),
                PanelBorder = MakeBrush(225, 255, 252, 245),
                PullTabBg = MakeBrush(216, 246, 241, 230),
                PullTabHoverBg = MakeBrush(245, 250, 246, 237),
                PullTabBorder = MakeBrush(230, 255, 252, 245),

                TextPrimary = MakeBrush(255, 34, 57, 59),
                TextSecondary = MakeBrush(255, 92, 118, 120),
                SectionHeader = MakeBrush(255, 74, 102, 104),

                PillBg = MakeBrush(145, 255, 253, 248),
                PillHoverBg = MakeBrush(215, 236, 230, 215),
                PillBorder = MakeBrush(120, 175, 185, 180),
                PillActiveBg = MakeBrush(255, 35, 65, 68),
                PillActiveText = MakeBrush(255, 246, 241, 230),

                TileBg = MakeBrush(82, 255, 253, 248),
                TileHoverBg = MakeBrush(205, 255, 253, 248),
                TileBorder = MakeBrush(85, 175, 186, 182),
                DropHighlightBg = MakeBrush(125, 130, 186, 184),
                DropHighlightBorder = MakeBrush(220, 48, 104, 108),

                Divider = MakeBrush(72, 112, 140, 138),
                SearchBg = MakeBrush(168, 255, 253, 248),
                SearchBorder = MakeBrush(125, 172, 186, 182),
                FooterBg = MakeBrush(95, 235, 229, 214),
                ScrollThumb = MakeBrush(110, 88, 118, 118),

                DialogBg = MakeBrush(255, 245, 240, 228),
                DialogCardBg = MakeBrush(255, 252, 249, 242),
                DialogInputBg = MakeBrush(255, 255, 255, 255),
                AccentButtonBg = MakeBrush(255, 35, 65, 68),
                AccentButtonText = MakeBrush(255, 246, 241, 230)
            };
        }

        public static AlmondPalette CreateDeepCeladon()
        {
            return new AlmondPalette
            {
                IsDark = true,
                ModeLabel = "深青釉",
                ModeBadge = "☾ 深青釉",

                PanelTint = MakeBrush(202, 26, 54, 60),
                PanelBorder = MakeBrush(88, 244, 239, 226),
                PullTabBg = MakeBrush(218, 26, 54, 60),
                PullTabHoverBg = MakeBrush(245, 36, 70, 77),
                PullTabBorder = MakeBrush(110, 244, 239, 226),

                TextPrimary = MakeBrush(255, 244, 239, 226),
                TextSecondary = MakeBrush(255, 182, 204, 202),
                SectionHeader = MakeBrush(255, 158, 190, 186),

                PillBg = MakeBrush(48, 244, 239, 226),
                PillHoverBg = MakeBrush(88, 244, 239, 226),
                PillBorder = MakeBrush(65, 244, 239, 226),
                PillActiveBg = MakeBrush(255, 244, 239, 226),
                PillActiveText = MakeBrush(255, 26, 54, 60),

                TileBg = MakeBrush(42, 244, 239, 226),
                TileHoverBg = MakeBrush(88, 244, 239, 226),
                TileBorder = MakeBrush(52, 244, 239, 226),
                DropHighlightBg = MakeBrush(92, 130, 196, 190),
                DropHighlightBorder = MakeBrush(215, 244, 239, 226),

                Divider = MakeBrush(58, 244, 239, 226),
                SearchBg = MakeBrush(45, 244, 239, 226),
                SearchBorder = MakeBrush(72, 244, 239, 226),
                FooterBg = MakeBrush(80, 16, 36, 40),
                ScrollThumb = MakeBrush(115, 220, 226, 218),

                DialogBg = MakeBrush(255, 28, 55, 61),
                DialogCardBg = MakeBrush(255, 36, 68, 75),
                DialogInputBg = MakeBrush(255, 22, 45, 50),
                AccentButtonBg = MakeBrush(255, 244, 239, 226),
                AccentButtonText = MakeBrush(255, 26, 54, 60)
            };
        }

        private static SolidColorBrush MakeBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
