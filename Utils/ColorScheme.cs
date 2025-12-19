using System;
using System.Drawing;

namespace RobotControlSystem.Utils
{
    /// <summary>
    /// Color scheme cho toàn bộ ứng dụng - Dark Theme
    /// </summary>
    public static class ColorScheme
    {
        // ===== BACKGROUND COLORS =====

        /// <summary>
        /// Màu nền chính của application
        /// </summary>
        public static Color Background = Color.FromArgb(30, 30, 40);

        /// <summary>
        /// Màu nền các panel chính
        /// </summary>
        public static Color Panel = Color.FromArgb(40, 40, 50);

        /// <summary>
        /// Màu nền các card/component nhỏ
        /// </summary>
        public static Color Card = Color.FromArgb(50, 50, 60);

        /// <summary>
        /// Màu nền hover
        /// </summary>
        public static Color Hover = Color.FromArgb(60, 60, 70);

        /// <summary>
        /// Màu nền selected
        /// </summary>
        public static Color Selected = Color.FromArgb(70, 70, 80);

        // ===== ACCENT COLORS =====

        /// <summary>
        /// Màu chính - Xanh dương
        /// </summary>
        public static Color Primary = Color.FromArgb(52, 152, 219);

        /// <summary>
        /// Màu thành công - Xanh lá
        /// </summary>
        public static Color Success = Color.FromArgb(46, 204, 113);

        /// <summary>
        /// Màu cảnh báo - Vàng
        /// </summary>
        public static Color Warning = Color.FromArgb(241, 196, 15);

        /// <summary>
        /// Màu nguy hiểm - Đỏ
        /// </summary>
        public static Color Danger = Color.FromArgb(231, 76, 60);

        /// <summary>
        /// Màu tím - Purple
        /// </summary>
        public static Color Purple = Color.FromArgb(155, 89, 182);

        /// <summary>
        /// Màu cam - Orange
        /// </summary>
        public static Color Orange = Color.FromArgb(230, 126, 34);

        /// <summary>
        /// Màu xanh ngọc - Teal
        /// </summary>
        public static Color Teal = Color.FromArgb(26, 188, 156);

        // ===== TEXT COLORS =====

        /// <summary>
        /// Màu text chính - Trắng
        /// </summary>
        public static Color TextPrimary = Color.White;

        /// <summary>
        /// Màu text phụ - Xám nhạt
        /// </summary>
        public static Color TextSecondary = Color.LightGray;

        /// <summary>
        /// Màu text mờ - Xám đậm
        /// </summary>
        public static Color TextMuted = Color.Gray;

        /// <summary>
        /// Màu text accent - Xanh lá sáng
        /// </summary>
        public static Color TextAccent = Color.LimeGreen;

        /// <summary>
        /// Màu text disable
        /// </summary>
        public static Color TextDisabled = Color.DarkGray;

        // ===== BORDER COLORS =====

        /// <summary>
        /// Màu viền mặc định
        /// </summary>
        public static Color Border = Color.FromArgb(70, 70, 80);

        /// <summary>
        /// Màu viền focus
        /// </summary>
        public static Color BorderFocus = Color.FromArgb(52, 152, 219);

        // ===== BUTTON COLORS =====

        public static class Button
        {
            public static Color Forward = Color.FromArgb(46, 204, 113);
            public static Color Backward = Color.FromArgb(231, 76, 60);
            public static Color Left = Color.FromArgb(241, 196, 15);
            public static Color Right = Color.FromArgb(52, 152, 219);
            public static Color Stop = Color.FromArgb(155, 89, 182);
            public static Color Emergency = Color.FromArgb(220, 53, 69);
        }

        // ===== SENSOR STATUS COLORS =====

        public static class Sensor
        {
            public static Color Normal = Color.LimeGreen;
            public static Color Warning = Color.Orange;
            public static Color Danger = Color.Red;
            public static Color Offline = Color.Gray;
        }

        // ===== RADAR COLORS =====

        public static class Radar
        {
            public static Color Background = Color.FromArgb(15, 15, 25);
            public static Color Grid = Color.FromArgb(0, 255, 0, 40);
            public static Color Line = Color.FromArgb(0, 255, 0, 80);
            public static Color Scan = Color.FromArgb(100, 0, 255, 0);
            public static Color ObstacleDanger = Color.Red;
            public static Color ObstacleWarning = Color.Orange;
            public static Color ObstacleSafe = Color.LimeGreen;
        }

        // ===== CHART COLORS =====

        public static class Chart
        {
            public static Color RPM_M1 = Color.FromArgb(52, 152, 219);
            public static Color RPM_M2 = Color.FromArgb(46, 204, 113);
            public static Color US_Front = Color.FromArgb(231, 76, 60);
            public static Color US_Left = Color.FromArgb(241, 196, 15);
            public static Color US_Right = Color.FromArgb(155, 89, 182);
            public static Color Battery = Color.FromArgb(26, 188, 156);
            public static Color LDR_Left = Color.FromArgb(230, 126, 34);
            public static Color LDR_Right = Color.FromArgb(192, 57, 43);
        }

        // ===== HELPER METHODS =====

        /// <summary>
        /// Lấy màu theo phần trăm (gradient từ đỏ → vàng → xanh)
        /// </summary>
        public static Color GetColorByPercent(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));

            if (percent < 20)
                return Danger;
            else if (percent < 50)
                return Warning;
            else if (percent < 80)
                return Orange;
            else
                return Success;
        }

        /// <summary>
        /// Lấy màu theo khoảng cách (ultrasonic)
        /// </summary>
        public static Color GetColorByDistance(int distanceMM)
        {
            if (distanceMM == 0)
                return Sensor.Offline;
            else if (distanceMM < 300)
                return Sensor.Danger;
            else if (distanceMM < 800)
                return Sensor.Warning;
            else
                return Sensor.Normal;
        }

        /// <summary>
        /// Làm tối màu (cho hiệu ứng hover)
        /// </summary>
        public static Color Darken(Color color, float factor = 0.8f)
        {
            return Color.FromArgb(
                color.A,
                (int)(color.R * factor),
                (int)(color.G * factor),
                (int)(color.B * factor)
            );
        }

        /// <summary>
        /// Làm sáng màu (cho hiệu ứng selected)
        /// </summary>
        public static Color Lighten(Color color, float factor = 1.2f)
        {
            return Color.FromArgb(
                color.A,
                Math.Min(255, (int)(color.R * factor)),
                Math.Min(255, (int)(color.G * factor)),
                Math.Min(255, (int)(color.B * factor))
            );
        }

        /// <summary>
        /// Làm trong suốt màu
        /// </summary>
        public static Color WithAlpha(Color color, int alpha)
        {
            alpha = Math.Max(0, Math.Min(255, alpha));
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }
    }
}