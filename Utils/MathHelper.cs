using System;

namespace RobotControlSystem.Utils
{
    /// <summary>
    /// Helper cho các phép tính toán học: IMU, encoder, navigation
    /// </summary>
    public static class MathHelper
    {
        // Constants
        public const double DEG_TO_RAD = Math.PI / 180.0;
        public const double RAD_TO_DEG = 180.0 / Math.PI;

        // ===== IMU CALCULATIONS =====

        /// <summary>
        /// Tính Pitch từ Accelerometer (độ nghiêng trước-sau)
        /// </summary>
        public static double CalculatePitch(short accX, short accY, short accZ)
        {
            if (accX == 0 && accY == 0 && accZ == 0)
                return 0;

            return Math.Atan2(accY, Math.Sqrt(accX * accX + accZ * accZ)) * RAD_TO_DEG;
        }

        /// <summary>
        /// Tính Roll từ Accelerometer (độ nghiêng trái-phải)
        /// </summary>
        public static double CalculateRoll(short accX, short accZ)
        {
            if (accX == 0 && accZ == 0)
                return 0;

            return Math.Atan2(-accX, accZ) * RAD_TO_DEG;
        }

        /// <summary>
        /// Tính Heading từ Magnetometer (hướng la bàn 0-360°)
        /// </summary>
        public static double CalculateHeading(short magX, short magY)
        {
            if (magX == 0 && magY == 0)
                return 0;

            double heading = Math.Atan2(magY, magX) * RAD_TO_DEG;
            if (heading < 0)
                heading += 360;

            return heading;
        }

        /// <summary>
        /// Tính Tilt-Compensated Heading (có tính đến pitch và roll)
        /// </summary>
        public static double CalculateTiltCompensatedHeading(
            short accX, short accY, short accZ,
            short magX, short magY, short magZ)
        {
            double pitch = CalculatePitch(accX, accY, accZ) * DEG_TO_RAD;
            double roll = CalculateRoll(accX, accZ) * DEG_TO_RAD;

            // Tilt compensation
            double magXComp = magX * Math.Cos(pitch) +
                             magZ * Math.Sin(pitch);

            double magYComp = magX * Math.Sin(roll) * Math.Sin(pitch) +
                             magY * Math.Cos(roll) -
                             magZ * Math.Sin(roll) * Math.Cos(pitch);

            double heading = Math.Atan2(magYComp, magXComp) * RAD_TO_DEG;
            if (heading < 0)
                heading += 360;

            return heading;
        }

        /// <summary>
        /// Lấy hướng la bàn dạng text (N, NE, E, SE, S, SW, W, NW)
        /// </summary>
        public static string GetCompassDirection(double heading)
        {
            heading = NormalizeAngle(heading);

            if (heading >= 337.5 || heading < 22.5) return "N";
            if (heading >= 22.5 && heading < 67.5) return "NE";
            if (heading >= 67.5 && heading < 112.5) return "E";
            if (heading >= 112.5 && heading < 157.5) return "SE";
            if (heading >= 157.5 && heading < 202.5) return "S";
            if (heading >= 202.5 && heading < 247.5) return "SW";
            if (heading >= 247.5 && heading < 292.5) return "W";
            if (heading >= 292.5 && heading < 337.5) return "NW";
            return "?";
        }

        // ===== ENCODER CALCULATIONS =====

        /// <summary>
        /// Tính khoảng cách từ encoder (meters)
        /// PPR = 1320 (pulses per revolution)
        /// Wheel diameter = 43mm → Circumference = 0.135m
        /// </summary>
        public static double EncoderToDistance(long encoderCount,
            float ppr = 1320f, float wheelCircumference = 0.135f)
        {
            return (encoderCount / ppr) * wheelCircumference;
        }

        /// <summary>
        /// Tính RPM từ encoder (delta count / delta time)
        /// </summary>
        public static double CalculateRPM(long deltaCount, long deltaTimeMs, float ppr = 1320f)
        {
            if (deltaTimeMs <= 0)
                return 0;

            double deltaTimeMin = deltaTimeMs / 60000.0;
            return (deltaCount / ppr) / deltaTimeMin;
        }

        /// <summary>
        /// Tính tốc độ tuyến tính (m/s) từ RPM
        /// </summary>
        public static double RPMToLinearSpeed(double rpm, float wheelCircumference = 0.135f)
        {
            return (rpm / 60.0) * wheelCircumference; // m/s
        }

        // ===== NAVIGATION CALCULATIONS =====

        /// <summary>
        /// Tính khoảng cách giữa 2 điểm (Euclidean distance)
        /// </summary>
        public static double Distance(double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Tính góc từ điểm A đến điểm B (degrees, 0-360°)
        /// </summary>
        public static double AngleTo(double x1, double y1, double x2, double y2)
        {
            double angle = Math.Atan2(y2 - y1, x2 - x1) * RAD_TO_DEG;
            if (angle < 0)
                angle += 360;
            return angle;
        }

        /// <summary>
        /// Tính angular error giữa 2 góc (-180 to +180)
        /// </summary>
        public static double AngularError(double currentAngle, double targetAngle)
        {
            double error = targetAngle - currentAngle;

            // Normalize to -180..+180
            while (error > 180) error -= 360;
            while (error < -180) error += 360;

            return error;
        }

        /// <summary>
        /// Normalize góc về 0-360°
        /// </summary>
        public static double NormalizeAngle(double angle)
        {
            angle = angle % 360;
            if (angle < 0)
                angle += 360;
            return angle;
        }

        // ===== PID CONTROLLER =====

        /// <summary>
        /// PID Controller đơn giản
        /// </summary>
        public class PIDController
        {
            public double Kp { get; set; }
            public double Ki { get; set; }
            public double Kd { get; set; }

            private double _integral = 0;
            private double _lastError = 0;
            private DateTime _lastTime = DateTime.Now;

            public PIDController(double kp = 1.0, double ki = 0.0, double kd = 0.0)
            {
                Kp = kp;
                Ki = ki;
                Kd = kd;
            }

            public double Calculate(double error)
            {
                DateTime now = DateTime.Now;
                double dt = (now - _lastTime).TotalSeconds;

                if (dt <= 0)
                    dt = 0.001;

                // Proportional
                double P = Kp * error;

                // Integral
                _integral += error * dt;
                double I = Ki * _integral;

                // Derivative
                double derivative = (error - _lastError) / dt;
                double D = Kd * derivative;

                // Update
                _lastError = error;
                _lastTime = now;

                return P + I + D;
            }

            public void Reset()
            {
                _integral = 0;
                _lastError = 0;
                _lastTime = DateTime.Now;
            }
        }

        // ===== UTILITY =====

        /// <summary>
        /// Clamp giá trị
        /// </summary>
        public static double Clamp(double value, double min, double max)
        {
            return (value < min) ? min : (value > max) ? max : value;
        }

        public static int Clamp(int value, int min, int max)
        {
            return (value < min) ? min : (value > max) ? max : value;
        }

        /// <summary>
        /// Map giá trị từ range này sang range khác
        /// </summary>
        public static double Map(double value, double fromMin, double fromMax,
                                 double toMin, double toMax)
        {
            return (value - fromMin) / (fromMax - fromMin) * (toMax - toMin) + toMin;
        }

        /// <summary>
        /// Làm mượt giá trị (exponential smoothing)
        /// </summary>
        public static double Smooth(double currentValue, double newValue, double alpha = 0.1)
        {
            return alpha * newValue + (1 - alpha) * currentValue;
        }

        /// <summary>
        /// Deadband - trả về 0 nếu value nằm trong [-threshold, +threshold]
        /// </summary>
        public static double Deadband(double value, double threshold)
        {
            return Math.Abs(value) < threshold ? 0 : value;
        }
    }
}