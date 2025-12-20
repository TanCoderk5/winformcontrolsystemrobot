using System;

namespace RobotControlSystem.Core
{
    /// <summary>
    /// Class lưu trữ toàn bộ dữ liệu cảm biến từ ESP32
    /// </summary>
    public class SensorData
    {
        // ===== MOTOR & ENCODER =====
        public float RPM_M1 { get; set; }
        public float RPM_M2 { get; set; }
        public float RPM_M3 { get; set; }
        public float RPM_M4 { get; set; }

        public long Encoder1 { get; set; }
        public long Encoder2 { get; set; }

        public float DistanceM1 { get; set; } // meters
        public float DistanceM2 { get; set; } // meters

        // ===== ULTRASONIC (chỉ còn trái và phải) =====
        public ushort US_Left { get; set; }  // mm
        public ushort US_Front { get; set; } 
        public ushort US_Right { get; set; } // mm

        // ===== LDR (Light Sensors) =====
        public ushort LDR_Left { get; set; }  // 0-4095
        public ushort LDR_Right { get; set; } // 0-4095
        public int LDR_Diff { get; set; }     // Left - Right

        // ===== IMU - Raw Data =====
        public short ACC_X { get; set; }
        public short ACC_Y { get; set; }
        public short ACC_Z { get; set; }

        public short MAG_X { get; set; }
        public short MAG_Y { get; set; }
        public short MAG_Z { get; set; }

        // ===== IMU - Calculated =====
        public double Pitch { get; set; }   // degrees
        public double Roll { get; set; }    // degrees
        public double Heading { get; set; } // degrees (0-360)

        // ===== SYSTEM STATUS =====
        public bool IsConnected { get; set; }
        public bool IsEnabled { get; set; }
        public int BatteryPercent { get; set; }
        public float BatteryVoltage { get; set; }

        public DateTime Timestamp { get; set; }

        // ===== CONSTRUCTOR =====
        public SensorData()
        {
            Timestamp = DateTime.Now;
            IsConnected = false;
            IsEnabled = false;
            BatteryPercent = 100;
            BatteryVoltage = 8.4f;
        }

        // ===== METHODS =====

        /// <summary>
        /// Tính toán Pitch và Roll từ Accelerometer
        /// </summary>
        public void CalculatePitchRoll()
        {
            if (ACC_X == 0 && ACC_Y == 0 && ACC_Z == 0)
                return;

            Pitch = Math.Atan2(ACC_Y, Math.Sqrt(ACC_X * ACC_X + ACC_Z * ACC_Z)) * 180.0 / Math.PI;
            Roll = Math.Atan2(-ACC_X, ACC_Z) * 180.0 / Math.PI;
        }

        /// <summary>
        /// Tính toán Heading từ Magnetometer
        /// </summary>
        public void CalculateHeading()
        {
            if (MAG_X == 0 && MAG_Y == 0)
                return;

            Heading = Math.Atan2(MAG_Y, MAG_X) * 180.0 / Math.PI;
            if (Heading < 0)
                Heading += 360;
        }

        /// <summary>
        /// Tính toán khoảng cách từ Encoder
        /// Công thức: Distance = (Encoder / PPR) * Wheel_Circumference
        /// PPR = 1320 (pulses per revolution)
        /// Wheel diameter = 43mm → Circumference = 0.135m
        /// </summary>
        public void CalculateDistance()
        {
            const float PPR = 1320f;
            const float WHEEL_CIRCUMFERENCE = 0.135f; // meters

            DistanceM1 = (Encoder1 / PPR) * WHEEL_CIRCUMFERENCE;
            DistanceM2 = (Encoder2 / PPR) * WHEEL_CIRCUMFERENCE;
        }

        /// <summary>
        /// Ước tính phần trăm pin dựa trên RPM trung bình
        /// (Càng chạy lâu → RPM cao → pin giảm)
        /// </summary>
        public void EstimateBattery()
        {
            float avgRpm = Math.Abs(RPM_M1 + RPM_M2) / 2.0f;
            BatteryPercent = Math.Max(20, 100 - (int)(avgRpm / 10));
            BatteryVoltage = 6.0f + (BatteryPercent / 100.0f) * 2.4f; // 6.0V-8.4V
        }

        /// <summary>
        /// Cập nhật tất cả giá trị tính toán
        /// </summary>
        public void UpdateCalculations()
        {
            CalculatePitchRoll();
            CalculateHeading();
            CalculateDistance();
            EstimateBattery();
            Timestamp = DateTime.Now;
        }

        /// <summary>
        /// Kiểm tra có vật cản nguy hiểm không (< 150mm)
        /// Check cả 3 sensors: Left, Front, Right
        /// </summary>
        public bool HasDangerousObstacle()
        {
            // Chỉ coi là nguy hiểm khi sensor đọc được VÀ < 150mm
            // Bỏ qua sensor = 0 (lỗi đọc hoặc out of range)
            bool leftDanger = (US_Left > 0 && US_Left < 150);
            bool frontDanger = (US_Front > 0 && US_Front < 150);  // ⭐ THÊM
            bool rightDanger = (US_Right > 0 && US_Right < 150);

            return leftDanger || frontDanger || rightDanger;  // ⭐ THÊM frontDanger
        }

        /// <summary>
        /// Kiểm tra có vật cản cảnh báo không (< 800mm)
        /// Chỉ check left và right sensor
        /// </summary>
        public bool HasWarningObstacle()
        {
            return (US_Left > 0 && US_Left < 800) ||
                   (US_Front > 0 && US_Front < 800) ||  // THÊM
                   (US_Right > 0 && US_Right < 800);
        }

        /// <summary>
        /// Lấy hướng la bàn dạng text (N, NE, E, SE, S, SW, W, NW)
        /// </summary>
        public string GetCompassDirection()
        {
            double h = Heading;
            if (h >= 337.5 || h < 22.5) return "N";
            if (h >= 22.5 && h < 67.5) return "NE";
            if (h >= 67.5 && h < 112.5) return "E";
            if (h >= 112.5 && h < 157.5) return "SE";
            if (h >= 157.5 && h < 202.5) return "S";
            if (h >= 202.5 && h < 247.5) return "SW";
            if (h >= 247.5 && h < 292.5) return "W";
            if (h >= 292.5 && h < 337.5) return "NW";
            return "?";
        }

        /// <summary>
        /// Xuất dữ liệu dạng CSV (đã bỏ US_Front)
        /// </summary>
        public string ToCSV()
        {
            return $"{Timestamp:yyyy-MM-dd HH:mm:ss.fff}," +
                   $"{RPM_M1:F1},{RPM_M2:F1},{RPM_M3:F1},{RPM_M4:F1}," +
                   $"{Encoder1},{Encoder2}," +
                   $"{US_Left},{US_Right}," +
                   $"{LDR_Left},{LDR_Right},{LDR_Diff}," +
                   $"{ACC_X},{ACC_Y},{ACC_Z}," +
                   $"{MAG_X},{MAG_Y},{MAG_Z}," +
                   $"{Pitch:F2},{Roll:F2},{Heading:F1}," +
                   $"{BatteryPercent},{BatteryVoltage:F2}";
        }

        /// <summary>
        /// Header cho CSV export (đã bỏ US_Front)
        /// </summary>
        public static string CSVHeader()
        {
            return "Timestamp,RPM_M1,RPM_M2,RPM_M3,RPM_M4," +
                   "Encoder1,Encoder2," +
                   "US_Left,US_Right," +
                   "LDR_Left,LDR_Right,LDR_Diff," +
                   "ACC_X,ACC_Y,ACC_Z," +
                   "MAG_X,MAG_Y,MAG_Z," +
                   "Pitch,Roll,Heading," +
                   "US_Left,US_Front,US_Right," +
                   "Battery%,BatteryVoltage";
        }

        /// <summary>
        /// Clone object
        /// </summary>
        public SensorData Clone()
        {
            return (SensorData)this.MemberwiseClone();
        }




    }
}