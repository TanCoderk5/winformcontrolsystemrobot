using System;

namespace RobotControlSystem.Core
{
    /// <summary>
    /// Engine xử lý các thuật toán tự động: Line Follower, Obstacle Avoidance, Wall Follower
    /// </summary>
    public class AutoPilotEngine
    {
        private MotorController _motorController;

        // Line Follower settings
        public int LF_BaseSpeed { get; set; } = 150;
        public int LF_Threshold { get; set; } = 1000;
        public float LF_Kp { get; set; } = 0.5f;  // Proportional gain

        // Obstacle Avoidance settings
        public int OA_SafeDistance { get; set; } = 300;   // mm - danger zone
        public int OA_WarnDistance { get; set; } = 800;   // mm - warning zone
        public int OA_BaseSpeed { get; set; } = 150;
        public int OA_TurnSpeed { get; set; } = 180;

        // Wall Follower settings
        public int WF_TargetDistance { get; set; } = 500; // mm
        public float WF_Kp { get; set; } = 0.3f;
        public int WF_BaseSpeed { get; set; } = 150;

        // Events
        public event EventHandler<AutoPilotDecisionEventArgs> DecisionMade;

        public AutoPilotEngine(MotorController motorController)
        {
            _motorController = motorController;
        }

        // ===== LINE FOLLOWER =====

        /// <summary>
        /// Thuật toán 
        /// 
        /// Follower (dùng 2 LDR)
        /// Algorithm: P-Controller
        /// Error = LDR_Left - LDR_Right
        /// Turn = Kp * Error
        /// </summary>
        /// <summary>
        /// Thuật toán Line Follower (dùng 2 LDR) - FIXED VERSION
        /// Algorithm: P-Controller
        /// Error = LDR_Left - LDR_Right
        /// Turn = Kp * Error
        /// </summary>
        public void LineFollower(SensorData sensor)
        {
            // ⭐ ENABLE motor
            _motorController.SetEnable(true);

            int ldrLeft = sensor.LDR_Left;
            int ldrRight = sensor.LDR_Right;

            // Calculate error (difference between sensors)
            int error = ldrLeft - ldrRight;
            sensor.LDR_Diff = error;

            // ⭐ DEBUG LOG
            Console.WriteLine($"[LF] LDR: L={ldrLeft} R={ldrRight} | Error={error} | Threshold={LF_Threshold}");

            string decision = "";
            int leftSpeed = 0;
            int rightSpeed = 0;

            // ⭐ FIX 1: Kiểm tra cả 2 sensor có đọc được không
            if (ldrLeft < 50 && ldrRight < 50)
            {
                // Cả 2 sensor đều tối (có thể không có vạch hoặc lỗi sensor)
                leftSpeed = 0;
                rightSpeed = 0;
                decision = "⚠️ NO LINE DETECTED - STOP";
                Console.WriteLine("[LF] ERROR: Both sensors dark - no line!");
            }
            // ⭐ FIX 2: Kiểm tra xem có đang ở trên vạch không
            else if (ldrLeft > 3000 && ldrRight > 3000)
            {
                // Cả 2 sensor đều sáng (nền trắng, không có vạch)
                leftSpeed = 0;
                rightSpeed = 0;
                decision = "⚠️ OFF LINE - SEARCHING";
                Console.WriteLine("[LF] WARNING: Both sensors bright - robot off line!");
            }
            // ⭐ LOGIC CHÍNH: Dead zone - đi thẳng
            else if (Math.Abs(error) < LF_Threshold)
            {
                leftSpeed = LF_BaseSpeed;
                rightSpeed = LF_BaseSpeed;
                decision = "STRAIGHT";
            }
            // Lệch trái - rẽ trái
            else if (error > 0)
            {
                int turn = (int)(LF_Kp * error);
                turn = Math.Min(turn, LF_BaseSpeed);

                leftSpeed = LF_BaseSpeed - turn;
                rightSpeed = LF_BaseSpeed + turn;

                // ⭐ Đảm bảo minimum speed
                leftSpeed = Math.Max(50, leftSpeed);
                rightSpeed = Math.Max(50, rightSpeed);

                decision = $"TURN LEFT (error: {error})";
            }
            // Lệch phải - rẽ phải
            else
            {
                int turn = (int)(LF_Kp * Math.Abs(error));
                turn = Math.Min(turn, LF_BaseSpeed);

                leftSpeed = LF_BaseSpeed + turn;
                rightSpeed = LF_BaseSpeed - turn;

                // ⭐ Đảm bảo minimum speed
                leftSpeed = Math.Max(50, leftSpeed);
                rightSpeed = Math.Max(50, rightSpeed);

                decision = $"TURN RIGHT (error: {error})";
            }

            // ⭐ DEBUG LOG
            Console.WriteLine($"[LF] Decision: {decision} | Speed: L={leftSpeed} R={rightSpeed}");

            // Send command
            _motorController.SetMotor(leftSpeed, rightSpeed, leftSpeed, rightSpeed);

            // Raise event
            DecisionMade?.Invoke(this, new AutoPilotDecisionEventArgs
            {
                Mode = "LINE_FOLLOWER",
                Decision = decision,
                LeftSpeed = leftSpeed,
                RightSpeed = rightSpeed,
                SensorData = sensor
            });
        }

        // ===== OBSTACLE AVOIDANCE =====

        // Lưu giá trị sensor trước đó để phát hiện xu hướng
        private int _prevLeftDist = 9999;
        private int _prevRightDist = 9999;
        private int _blindSpotCounter = 0;  // Đếm số lần phát hiện blind spot

        /// <summary>
        /// Thuật toán Obstacle Avoidance - CẬP NHẬT SỬ DỤNG 3 CẢM BIẾN (Left, Front, Right)
        /// Với 3 cảm biến, không còn blind spot ở giữa!
        /// 
        /// Logic ưu tiên:
        /// 1. Phát hiện vật cản THẲNG TRƯỚC (Front < 300mm) → Xử lý khẩn cấp
        /// 2. CẢ 3 sensor < 200mm → Lùi lại
        /// 3. Front + 1 bên < 300mm → Quẹo MẠNH sang bên an toàn
        /// 4. 1 sensor < 600mm → Điều chỉnh hướng
        /// 5. Clear → Đi thẳng
        /// </summary>
        public void ObstacleAvoidance(SensorData sensor)
        {
            // 1. ENABLE motor
            _motorController.SetEnable(true);

            ushort left = sensor.US_Left;
            ushort front = sensor.US_Front;   // ⭐ THÊM cảm biến trước
            ushort right = sensor.US_Right;

            string decision = "";

            // 2. Xử lý timeout (0 = không phát hiện = xa)
            int leftDist = (left == 0) ? 9999 : left;
            int frontDist = (front == 0) ? 9999 : front;  // ⭐ THÊM
            int rightDist = (right == 0) ? 9999 : right;

            // 3. ⭐ PRIORITY 0: VẬT CẢN THẲNG TRƯỚC (Front < 300mm) - KHẨN CẤP!
            if (frontDist < 300)
            {
                // Kiểm tra 2 bên để quyết định hướng quẹo
                if (leftDist > rightDist + 100)
                {
                    // Bên trái rộng hơn → quẹo trái
                    _motorController.TurnLeft(OA_TurnSpeed);
                    decision = $"🚨 FRONT BLOCKED! Turn LEFT (F:{front} L:{left} > R:{right})";
                }
                else if (rightDist > leftDist + 100)
                {
                    // Bên phải rộng hơn → quẹo phải
                    _motorController.TurnRight(OA_TurnSpeed);
                    decision = $"🚨 FRONT BLOCKED! Turn RIGHT (F:{front} R:{right} > L:{left})";
                }
                else if (leftDist < 200 && rightDist < 200)
                {
                    // Cả 2 bên đều kẹt → lùi lại
                    _motorController.MoveBackward(OA_BaseSpeed);
                    decision = $"⛔ TRAPPED! Backing up (F:{front} L:{left} R:{right})";
                }
                else
                {
                    // Quẹo sang bên nào có khoảng trống hơn (dù chỉ 1 chút)
                    if (leftDist >= rightDist)
                    {
                        _motorController.TurnLeft(OA_TurnSpeed);
                        decision = $"⚠️ FRONT! Turn LEFT (F:{front} L:{left}≥R:{right})";
                    }
                    else
                    {
                        _motorController.TurnRight(OA_TurnSpeed);
                        decision = $"⚠️ FRONT! Turn RIGHT (F:{front} R:{right}>L:{left})";
                    }
                }
            }
            // 4. PRIORITY 1: CẢ 3 BÊN ĐỀU RẤT GẦN (<200mm) - DEAD END
            else if (leftDist < 200 && frontDist < 200 && rightDist < 200)
            {
                _motorController.MoveBackward(OA_BaseSpeed);
                decision = $"⛔ DEAD END! Backing up (L:{left} F:{front} R:{right})";
            }
            // 5. PRIORITY 2: 2 TRONG 3 CẢM BIẾN < 300mm
            else if ((leftDist < 300 && frontDist < 300) ||
                     (frontDist < 300 && rightDist < 300) ||
                     (leftDist < 300 && rightDist < 300))
            {
                // Tìm hướng an toàn nhất (sensor có giá trị lớn nhất)
                if (leftDist >= frontDist && leftDist >= rightDist)
                {
                    _motorController.TurnLeft(OA_TurnSpeed);
                    decision = $"↩️ SHARP LEFT (L:{left} > F:{front},R:{right})";
                }
                else if (rightDist >= frontDist && rightDist >= leftDist)
                {
                    _motorController.TurnRight(OA_TurnSpeed);
                    decision = $"↪️ SHARP RIGHT (R:{right} > F:{front},L:{left})";
                }
                else
                {
                    // Front rộng nhất nhưng vẫn < 300mm → giảm tốc đi thẳng
                    _motorController.MoveForward(OA_BaseSpeed / 2);
                    decision = $"⬆️ SLOW FORWARD (F:{front} > L:{left},R:{right})";
                }
            }
            // 6. PRIORITY 3: 1 CẢM BIẾN < 300mm
            else if (leftDist < 300 || frontDist < 300 || rightDist < 300)
            {
                if (frontDist < 300)
                {
                    // Front gần → quẹo sang bên rộng hơn
                    if (leftDist > rightDist)
                    {
                        _motorController.ArcLeft(OA_BaseSpeed, OA_BaseSpeed / 2);
                        decision = $"↖️ ARC LEFT (F:{front} L:{left} > R:{right})";
                    }
                    else
                    {
                        _motorController.ArcRight(OA_BaseSpeed, OA_BaseSpeed / 2);
                        decision = $"↗️ ARC RIGHT (F:{front} R:{right} > L:{left})";
                    }
                }
                else if (leftDist < 300)
                {
                    // Vật cản bên trái → quẹo phải
                    _motorController.ArcRight(OA_BaseSpeed, OA_BaseSpeed / 2);
                    decision = $"↗️ AVOID LEFT (L:{left} F:{front} R:{right})";
                }
                else // rightDist < 300
                {
                    // Vật cản bên phải → quẹo trái
                    _motorController.ArcLeft(OA_BaseSpeed, OA_BaseSpeed / 2);
                    decision = $"↖️ AVOID RIGHT (R:{right} F:{front} L:{left})";
                }
            }
            // 7. PRIORITY 4: WARNING ZONE (300-600mm)
            else if (leftDist < 600 || frontDist < 600 || rightDist < 600)
            {
                if (frontDist < 600)
                {
                    // Front trong warning zone → giảm tốc
                    _motorController.MoveForward(OA_BaseSpeed * 2 / 3);
                    decision = $"⚠️ SLOW (F:{front} warning)";
                }
                else
                {
                    // Chỉ 1 bên trong warning → điều chỉnh nhẹ
                    if (leftDist < rightDist - 100)
                    {
                        _motorController.ArcRight(OA_BaseSpeed, OA_BaseSpeed / 4);
                        decision = $"↗️ ADJUST RIGHT (L:{left} < R:{right})";
                    }
                    else if (rightDist < leftDist - 100)
                    {
                        _motorController.ArcLeft(OA_BaseSpeed, OA_BaseSpeed / 4);
                        decision = $"↖️ ADJUST LEFT (R:{right} < L:{left})";
                    }
                    else
                    {
                        _motorController.MoveForward(OA_BaseSpeed);
                        decision = $"⬆️ FORWARD (L:{left} F:{front} R:{right})";
                    }
                }
            }
            // 8. PRIORITY 5: FAR WARNING (600-1000mm)
            else if (leftDist < 1000 || frontDist < 1000 || rightDist < 1000)
            {
                _motorController.MoveForward(OA_BaseSpeed * 4 / 5);
                decision = $"⬆️ FORWARD - obstacle ahead (L:{left} F:{front} R:{right})";
            }
            // 9. ALL CLEAR
            else
            {
                _motorController.MoveForward(OA_BaseSpeed);

                string lStr = (left == 0) ? "CLEAR" : $"{left}mm";
                string fStr = (front == 0) ? "CLEAR" : $"{front}mm";  // ⭐ THÊM
                string rStr = (right == 0) ? "CLEAR" : $"{right}mm";

                decision = $"⬆️ FULL SPEED (L:{lStr} F:{fStr} R:{rStr})";  // ⭐ THÊM
            }

            // 10. Raise event
            DecisionMade?.Invoke(this, new AutoPilotDecisionEventArgs
            {
                Mode = "OBSTACLE_AVOIDANCE",
                Decision = decision,
                LeftSpeed = _motorController.CurrentM1,
                RightSpeed = _motorController.CurrentM2,
                SensorData = sensor
            });
        }

        // ⭐ LƯU Ý: XÓA CODE CŨ VỀ BLIND SPOT DETECTION
        // Không cần nữa vì đã có cảm biến Front!
        // Xóa các biến: _prevLeftDist, _prevRightDist, _blindSpotCounter

        // ===== WALL FOLLOWER =====

        /// <summary>
        /// Thuật toán Wall Follower (đi sát tường bên trái)
        /// Algorithm: PID Controller
        /// Error = US_Left - TargetDistance
        /// Correction = Kp * Error
        /// LeftSpeed = BaseSpeed + Correction
        /// RightSpeed = BaseSpeed - Correction
        /// </summary>
        /// <summary>
        /// Thuật toán Wall Follower (đi sát tường bên trái) - FIXED VERSION
        /// Algorithm: P Controller
        /// Error = US_Left - TargetDistance
        /// Correction = Kp * Error
        /// </summary>
        public void WallFollowerLeft(SensorData sensor)
        {
            // ⭐ FIX 1: ENABLE motor
            _motorController.SetEnable(true);

            ushort left = sensor.US_Left;

            // ⭐ DEBUG LOG
            Console.WriteLine($"[WF] US_Left: {left}mm | Target: {WF_TargetDistance}mm | Kp: {WF_Kp}");

            string decision = "";
            int leftSpeed = 0;
            int rightSpeed = 0;

            // ⭐ FIX 2: Kiểm tra sensor có hợp lệ không
            if (left > 0 && left < 4000)  // Sensor đọc được (20-4000mm)
            {
                // Calculate error
                int error = (int)left - WF_TargetDistance;
                int correction = (int)(WF_Kp * error);

                // ⭐ DEBUG LOG
                Console.WriteLine($"[WF] Error: {error}mm | Correction: {correction}");

                // Apply correction
                leftSpeed = WF_BaseSpeed + correction;
                rightSpeed = WF_BaseSpeed - correction;

                // ⭐ FIX 3: Clamp speeds NHƯNG ĐẢM BẢO MINIMUM SPEED
                leftSpeed = Math.Max(50, Math.Min(255, leftSpeed));
                rightSpeed = Math.Max(50, Math.Min(255, rightSpeed));

                // ⭐ FIX 4: Nếu speed âm (lùi) → chuyển thành quay
                if (leftSpeed < 0 || rightSpeed < 0)
                {
                    // Quay tại chỗ thay vì lùi
                    leftSpeed = Math.Abs(leftSpeed);
                    rightSpeed = -Math.Abs(rightSpeed);
                    decision = $"⚠️ SPIN ADJUST (too close: {left}mm)";
                }
                else if (error > 100)
                {
                    decision = $"↖️ MOVE LEFT (too far: {left}mm)";
                }
                else if (error < -100)
                {
                    decision = $"↗️ MOVE RIGHT (too close: {left}mm)";
                }
                else
                {
                    decision = $"⬆️ FOLLOW WALL (distance: {left}mm)";
                }
            }
            else if (left == 0)  // ⭐ TIMEOUT - Không có tường
            {
                // Search mode: Quay trái chậm để tìm tường
                leftSpeed = WF_BaseSpeed;
                rightSpeed = WF_BaseSpeed / 2;
                decision = "🔍 SEARCHING WALL (timeout)";
                Console.WriteLine("[WF] No wall detected - SEARCHING");
            }
            else  // ⭐ Out of range (> 4000mm)
            {
                // Tường quá xa, tăng tốc tiến gần
                leftSpeed = WF_BaseSpeed + 50;
                rightSpeed = WF_BaseSpeed + 50;
                decision = $"⚠️ WALL TOO FAR ({left}mm) - APPROACHING";
                Console.WriteLine($"[WF] Wall too far: {left}mm");
            }

            // ⭐ DEBUG LOG
            Console.WriteLine($"[WF] Decision: {decision} | Speed: L={leftSpeed} R={rightSpeed}");

            // ⭐ FIX 5: Gửi lệnh với Enable
            _motorController.SetMotor(leftSpeed, rightSpeed, leftSpeed, rightSpeed);

            // Raise event
            DecisionMade?.Invoke(this, new AutoPilotDecisionEventArgs
            {
                Mode = "WALL_FOLLOWER_LEFT",
                Decision = decision,
                LeftSpeed = leftSpeed,
                RightSpeed = rightSpeed,
                SensorData = sensor
            });
        }

        // ===== ADVANCED: WAYPOINT NAVIGATION =====

        /// <summary>
        /// Di chuyển đến tọa độ mục tiêu (yêu cầu IMU compass)
        /// </summary>
        public void NavigateToHeading(SensorData sensor, double targetHeading, int speed = 150)
        {
            double currentHeading = sensor.Heading;
            double error = targetHeading - currentHeading;

            // Normalize error to -180..+180
            while (error > 180) error -= 360;
            while (error < -180) error += 360;

            string decision = "";
            int leftSpeed = 0;
            int rightSpeed = 0;

            // Tolerance: ±5 degrees
            if (Math.Abs(error) < 5)
            {
                // Go straight
                leftSpeed = rightSpeed = speed;
                decision = $"ON TARGET ({currentHeading:F0}°)";
            }
            else if (error > 0)
            {
                // Turn left
                int turnRate = (int)(Math.Min(Math.Abs(error) / 180.0, 1.0) * speed);
                leftSpeed = speed - turnRate;
                rightSpeed = speed + turnRate;
                decision = $"TURN LEFT (error: {error:F0}°)";
            }
            else
            {
                // Turn right
                int turnRate = (int)(Math.Min(Math.Abs(error) / 180.0, 1.0) * speed);
                leftSpeed = speed + turnRate;
                rightSpeed = speed - turnRate;
                decision = $"TURN RIGHT (error: {error:F0}°)";
            }

            _motorController.SetMotor(leftSpeed, rightSpeed, leftSpeed, rightSpeed);

            DecisionMade?.Invoke(this, new AutoPilotDecisionEventArgs
            {
                Mode = "WAYPOINT_NAVIGATION",
                Decision = decision,
                LeftSpeed = leftSpeed,
                RightSpeed = rightSpeed,
                SensorData = sensor
            });
        }

        // ===== EMERGENCY STOP =====

        /// <summary>
        /// Kiểm tra an toàn và dừng nếu cần
        /// </summary>
        public bool SafetyCheck(SensorData sensor)
        {
            if (sensor.HasDangerousObstacle())
            {
                _motorController.StopAll();

                DecisionMade?.Invoke(this, new AutoPilotDecisionEventArgs
                {
                    Mode = "SAFETY_CHECK",
                    Decision = "EMERGENCY STOP - DANGEROUS OBSTACLE",
                    LeftSpeed = 0,
                    RightSpeed = 0,
                    SensorData = sensor
                });

                return false; // Not safe
            }

            return true; // Safe
        }
    }

    // ===== EVENT ARGS =====

    public class AutoPilotDecisionEventArgs : EventArgs
    {
        public string Mode { get; set; }
        public string Decision { get; set; }
        public int LeftSpeed { get; set; }
        public int RightSpeed { get; set; }
        public SensorData SensorData { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}