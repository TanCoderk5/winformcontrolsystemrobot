using System;
using NModbus;

namespace RobotControlSystem.Core
{
    /// <summary>
    /// Controller điều khiển 4 động cơ qua Modbus
    /// </summary>
    public class MotorController
    {
        private IModbusMaster _master;
        private byte _slaveID;
        private readonly object _lock = new object();

        // Modbus addresses
        private const ushort HR_M1_PWM = 0;
        private const ushort HR_M2_PWM = 1;
        private const ushort HR_M3_PWM = 2;
        private const ushort HR_M4_PWM = 3;
        private const ushort HR_ENABLE = 10;
        private long _lastEnc1 = 0;
        private long _lastEnc2 = 0;

        // PWM offset (ESP32 expects 0-2000, where 1000 = 0)
        private const int PWM_OFFSET = 1000;

        // ⭐ THÊM: MOTOR SCALE FACTORS (fix bánh chậm)
        public float ScaleM1 { get; set; } = 1.0f;
        public float ScaleM2 { get; set; } = 1.0f;
        public float ScaleM3 { get; set; } = 1.2f;  // ⭐ Tăng M3 25% (bánh dưới trái chậm)
        public float ScaleM4 { get; set; } = 1.0f;

        // Current state
        public int CurrentM1 { get; private set; }
        public int CurrentM2 { get; private set; }
        public int CurrentM3 { get; private set; }
        public int CurrentM4 { get; private set; }
        public bool IsEnabled { get; private set; }

        // Events
        public event EventHandler<MotorCommandEventArgs> CommandSent;
        public event EventHandler<string> ErrorOccurred;

        public MotorController(IModbusMaster master, byte slaveID)
        {
            _master = master;
            _slaveID = slaveID;
            IsEnabled = false;
        }

        // ===== BASIC MOTOR CONTROL =====

        /// <summary>
        /// Set PWM cho 4 động cơ (-255 to +255)
        /// ⭐ ĐÃ FIX: Áp dụng scale factor cho từng motor
        /// </summary>
        public bool SetMotor(int m1, int m2, int m3, int m4)
        {
            try
            {
                // ⭐ ÁP DỤNG SCALE FACTOR TRƯỚC KHI CLAMP
                m1 = (int)(m1 * ScaleM1);
                m2 = (int)(m2 * ScaleM2);
                m3 = (int)(m3 * ScaleM3);  // ⭐ M3 sẽ được nhân 1.25
                m4 = (int)(m4 * ScaleM4);

                // Clamp values
                m1 = Clamp(m1, -255, 255);
                m2 = Clamp(m2, -255, 255);
                m3 = Clamp(m3, -255, 255);
                m4 = Clamp(m4, -255, 255);

                // Convert to Modbus format (add offset)
                ushort[] values = new ushort[]
                {
                    (ushort)(m1 + PWM_OFFSET),
                    (ushort)(m2 + PWM_OFFSET),
                    (ushort)(m3 + PWM_OFFSET),
                    (ushort)(m4 + PWM_OFFSET)
                };

                lock (_lock)
                {
                    _master.WriteMultipleRegisters(_slaveID, HR_M1_PWM, values);
                }

                // Update state
                CurrentM1 = m1;
                CurrentM2 = m2;
                CurrentM3 = m3;
                CurrentM4 = m4;

                // Raise event
                CommandSent?.Invoke(this, new MotorCommandEventArgs
                {
                    M1 = m1,
                    M2 = m2,
                    M3 = m3,
                    M4 = m4,
                    Action = "SetMotor"
                });

                return true;
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"SetMotor error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Enable/Disable động cơ
        /// </summary>
        public bool SetEnable(bool enable)
        {
            try
            {
                lock (_lock)
                {
                    _master.WriteSingleRegister(_slaveID, HR_ENABLE, (ushort)(enable ? 1 : 0));
                }

                IsEnabled = enable;
                return true;
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"SetEnable error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Dừng tất cả động cơ
        /// </summary>
        public bool StopAll()
        {
            bool success = SetMotor(0, 0, 0, 0);
            if (success)
                SetEnable(false);
            return success;
        }

        // ===== HIGH-LEVEL MOVEMENT COMMANDS =====

        /// <summary>
        /// Di chuyển tiến
        /// </summary>
        public bool MoveForward(int speed)
        {
            SetEnable(true);
            return SetMotor(speed, speed, speed, speed);
        }

        /// <summary>
        /// Di chuyển lùi
        /// </summary>
        public bool MoveBackward(int speed)
        {
            SetEnable(true);
            return SetMotor(-speed, -speed, -speed, -speed);
        }

        /// <summary>
        /// Xoay trái (tại chỗ)
        /// </summary>
        public bool TurnLeft(int speed)
        {
            SetEnable(true);
            return SetMotor(-speed, speed, -speed, speed);
        }

        /// <summary>
        /// Xoay phải (tại chỗ)
        /// </summary>
        public bool TurnRight(int speed)
        {
            SetEnable(true);
            return SetMotor(speed, -speed, speed, -speed);
        }

        /// <summary>
        /// Di chuyển chéo trái-trước (Mecanum)
        /// </summary>
        public bool StrafeLeftForward(int speed)
        {
            SetEnable(true);
            return SetMotor(0, speed, speed, 0);
        }

        /// <summary>
        /// Di chuyển chéo phải-trước (Mecanum)
        /// </summary>
        public bool StrafeRightForward(int speed)
        {
            SetEnable(true);
            return SetMotor(speed, 0, 0, speed);
        }

        /// <summary>
        /// Rẽ cong trái (Forward + Turn Left)
        /// </summary>
        public bool ArcLeft(int speed, int turnRate)
        {
            SetEnable(true);
            int left = speed - turnRate;
            int right = speed + turnRate;
            return SetMotor(left, right, left, right);
        }

        /// <summary>
        /// Rẽ cong phải (Forward + Turn Right)
        /// </summary>
        public bool ArcRight(int speed, int turnRate)
        {
            SetEnable(true);
            int left = speed + turnRate;
            int right = speed - turnRate;
            return SetMotor(left, right, left, right);
        }

        // ===== ADVANCED CONTROL =====

        /// <summary>
        /// Điều khiển mượt mà với acceleration/deceleration
        /// </summary>
        public async System.Threading.Tasks.Task SmoothMove(
            int targetM1, int targetM2, int targetM3, int targetM4,
            int stepDelay = 20)
        {
            int steps = 10;
            int deltaM1 = (targetM1 - CurrentM1) / steps;
            int deltaM2 = (targetM2 - CurrentM2) / steps;
            int deltaM3 = (targetM3 - CurrentM3) / steps;
            int deltaM4 = (targetM4 - CurrentM4) / steps;

            for (int i = 0; i < steps; i++)
            {
                int m1 = CurrentM1 + deltaM1;
                int m2 = CurrentM2 + deltaM2;
                int m3 = CurrentM3 + deltaM3;
                int m4 = CurrentM4 + deltaM4;

                SetMotor(m1, m2, m3, m4);
                await System.Threading.Tasks.Task.Delay(stepDelay);
            }

            // Final target
            SetMotor(targetM1, targetM2, targetM3, targetM4);
        }

        /// <summary>
        /// Điều khiển theo joystick (X: -1 to +1, Y: -1 to +1)
        /// </summary>
        public bool JoystickControl(float x, float y, int maxSpeed)
        {
            // Normalize input
            x = Clamp(x, -1f, 1f);
            y = Clamp(y, -1f, 1f);

            // Calculate motor speeds
            float left = y + x;
            float right = y - x;

            // Normalize to -1..+1
            float max = Math.Max(Math.Abs(left), Math.Abs(right));
            if (max > 1f)
            {
                left /= max;
                right /= max;
            }

            // Scale to maxSpeed
            int m1 = (int)(left * maxSpeed);
            int m2 = (int)(right * maxSpeed);
            int m3 = (int)(left * maxSpeed);
            int m4 = (int)(right * maxSpeed);

            SetEnable(true);
            return SetMotor(m1, m2, m3, m4);
        }

        /// <summary>
        /// Fine tuning - điều chỉnh offset từng bánh (để đi thẳng)
        /// </summary>
        public bool ApplyTuning(int offsetM1, int offsetM2, int offsetM3, int offsetM4)
        {
            int m1 = Clamp(CurrentM1 + offsetM1, -255, 255);
            int m2 = Clamp(CurrentM2 + offsetM2, -255, 255);
            int m3 = Clamp(CurrentM3 + offsetM3, -255, 255);
            int m4 = Clamp(CurrentM4 + offsetM4, -255, 255);

            return SetMotor(m1, m2, m3, m4);
        }

        // ⭐ THÊM: HÀM LOAD SCALE FACTORS
        /// <summary>
        /// Load scale factors cho 4 motor
        /// </summary>
        public void LoadScale(float s1, float s2, float s3, float s4)
        {
            ScaleM1 = Clamp(s1, 0.5f, 2.0f);
            ScaleM2 = Clamp(s2, 0.5f, 2.0f);
            ScaleM3 = Clamp(s3, 0.5f, 2.0f);
            ScaleM4 = Clamp(s4, 0.5f, 2.0f);
        }

        /// <summary>
        /// Get thông tin scale factors hiện tại
        /// </summary>
        public string GetScaleInfo()
        {
            return $"M1:{ScaleM1:F2} M2:{ScaleM2:F2} M3:{ScaleM3:F2} M4:{ScaleM4:F2}";
        }

        // ===== UTILITY =====

        private int Clamp(int value, int min, int max)
        {
            return (value < min) ? min : (value > max) ? max : value;
        }

        private float Clamp(float value, float min, float max)
        {
            return (value < min) ? min : (value > max) ? max : value;
        }
    }

    // ===== EVENT ARGS =====

    public class MotorCommandEventArgs : EventArgs
    {
        public int M1 { get; set; }
        public int M2 { get; set; }
        public int M3 { get; set; }
        public int M4 { get; set; }
        public string Action { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}