using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RobotControlSystem.Core;
using RobotControlSystem.Utils;

namespace RobotControlSystem.Forms
{
    public partial class FrmAutoPilot : Form
    {
        private ModbusManager _modbusManager;
        private MotorController _motorController;
        private AutoPilotEngine _autoPilotEngine;
        private SensorData _sensorData;
        private Logger _logger;

        // UI Components
        private ComboBox _cboMode;
        private TrackBar _trkBaseSpeed;
        private TrackBar _trkThreshold;
        private TrackBar _trkKp;
        private Label _lblBaseSpeed;
        private Label _lblThreshold;
        private Label _lblKp;
        private Panel _feedbackPanel;
        private Label _lblDecision;
        private Label _lblSensorValues;
        private Button _btnStart;
        private Button _btnPause;
        private Button _btnStop;

        // Timers
        private System.Windows.Forms.Timer _readTimer;
        private System.Windows.Forms.Timer _autoTimer;

        // State
        private bool _isRunning = false;
        private bool _isPaused = false;
        private string _currentMode = "LINE_FOLLOWER";

        // Lock
        private readonly object _modbusLock = new object();

        public FrmAutoPilot(ModbusManager modbusManager, MotorController motorController,
                           AutoPilotEngine autoPilotEngine, SensorData sensorData, Logger logger)
        {
            InitializeComponent();

            _modbusManager = modbusManager;
            _motorController = motorController;
            _autoPilotEngine = autoPilotEngine;
            _sensorData = sensorData;
            _logger = logger;

            // Subscribe to autopilot events
            _autoPilotEngine.DecisionMade += OnAutoPilotDecision;
        }

        private void FrmAutoPilot_Load(object sender, EventArgs e)
        {
            this.BackColor = ColorScheme.Background;
            this.Dock = DockStyle.Fill;

            CreateUI();

            // Start sensor reading timer
            _readTimer = new System.Windows.Forms.Timer();
            _readTimer.Interval = 100; // 100ms
            _readTimer.Tick += ReadTimer_Tick;
            _readTimer.Start();

            // Auto pilot execution timer
            _autoTimer = new System.Windows.Forms.Timer();
            _autoTimer.Interval = 50; // 50ms - fast execution
            _autoTimer.Tick += AutoTimer_Tick;

            _logger.Info("Auto Pilot initialized");
        }

        private void CreateUI()
        {
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(10),
                BackColor = ColorScheme.Background
            };

            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 70F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));

            mainLayout.Controls.Add(CreateModeSelectionPanel(), 0, 0);
            mainLayout.Controls.Add(CreateFeedbackPanel(), 1, 0);

            var controlPanel = CreateControlPanel();
            mainLayout.SetColumnSpan(controlPanel, 2);
            mainLayout.Controls.Add(controlPanel, 0, 1);

            this.Controls.Add(mainLayout);
        }

        // ===== MODE SELECTION PANEL =====

        private Panel CreateModeSelectionPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            int y = 10;

            var lblTitle = new Label
            {
                Text = "🤖 SELECT AUTONOMOUS MODE",
                Location = new Point(10, y),
                Size = new Size(panel.Width - 20, 40),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Purple
            };
            panel.Controls.Add(lblTitle);
            y += 50;

            // Mode selector
            var lblMode = new Label
            {
                Text = "Mode:",
                Location = new Point(20, y),
                Size = new Size(100, 30),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblMode);

            _cboMode = new ComboBox
            {
                Location = new Point(130, y),
                Size = new Size(panel.Width - 150, 30),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cboMode.Items.AddRange(new object[] {
        "🛤️ LINE FOLLOWER",

        "🚧 OBSTACLE AVOIDANCE",

        "🧱 WALL FOLLOWER (Left)"
    });
            _cboMode.SelectedIndex = 0;
            _cboMode.SelectedIndexChanged += CboMode_SelectedIndexChanged;
            panel.Controls.Add(_cboMode);
            y += 50;

            // Parameters
            var grpParams = new GroupBox
            {
                Text = "🎛️ PARAMETERS",
                Location = new Point(10, y),
                Size = new Size(panel.Width - 20, 400),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                Padding = new Padding(10)
            };

            int py = 30;

            // Base Speed
            _lblBaseSpeed = new Label
            {
                Text = "Base Speed: 150",
                Location = new Point(10, py),
                Size = new Size(250, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            grpParams.Controls.Add(_lblBaseSpeed);
            py += 30;

            _trkBaseSpeed = new TrackBar
            {
                Location = new Point(10, py),
                Size = new Size(grpParams.Width - 30, 45),
                Minimum = 50,
                Maximum = 255,
                Value = 150,
                TickFrequency = 25
            };
            _trkBaseSpeed.ValueChanged += (s, e) =>
            {
                _lblBaseSpeed.Text = $"Base Speed: {_trkBaseSpeed.Value}";
                _autoPilotEngine.LF_BaseSpeed = _trkBaseSpeed.Value;
                _autoPilotEngine.OA_BaseSpeed = _trkBaseSpeed.Value;
                _autoPilotEngine.WF_BaseSpeed = _trkBaseSpeed.Value;
            };
            grpParams.Controls.Add(_trkBaseSpeed);
            py += 60;

            // Threshold
            _lblThreshold = new Label
            {
                Text = "Threshold: 1000",
                Location = new Point(10, py),
                Size = new Size(250, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            grpParams.Controls.Add(_lblThreshold);
            py += 30;

            _trkThreshold = new TrackBar
            {
                Location = new Point(10, py),
                Size = new Size(grpParams.Width - 30, 45),
                Minimum = 150,
                Maximum = 800,
                Value = 300,
                TickFrequency = 50
            };
            _trkThreshold.ValueChanged += (s, e) =>
            {
                _lblThreshold.Text = $"Threshold: {_trkThreshold.Value}";
                _autoPilotEngine.LF_Threshold = _trkThreshold.Value;
            };
            grpParams.Controls.Add(_trkThreshold);
            py += 60;

            // Kp (Proportional gain)
            _lblKp = new Label
            {
                Text = "Kp Gain: 0.5",
                Location = new Point(10, py),
                Size = new Size(250, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            grpParams.Controls.Add(_lblKp);
            py += 30;

            _trkKp = new TrackBar
            {
                Location = new Point(10, py),
                Size = new Size(grpParams.Width - 30, 45),
                Minimum = 1,
                Maximum = 20,
                Value = 5,
                TickFrequency = 2
            };
            _trkKp.ValueChanged += (s, e) =>
            {
                float kp = _trkKp.Value / 10.0f;
                _lblKp.Text = $"Kp Gain: {kp:F1}";
                _autoPilotEngine.LF_Kp = kp;
                _autoPilotEngine.WF_Kp = kp / 2; // Wall follower uses lower Kp
            };
            grpParams.Controls.Add(_trkKp);
            py += 70;

            // Description
            var lblDesc = new Label
            {
                Text = "💡 Adjust parameters for optimal performance.\n" +
                       "• Base Speed: Robot speed (50-255)\n" +
                       "• Threshold: Sensor trigger value\n" +
                       "• Kp: Turn aggressiveness (0.1-2.0)",
                Location = new Point(10, py),
                Size = new Size(grpParams.Width - 20, 100),
                Font = new Font("Segoe UI", 8, FontStyle.Italic),
                ForeColor = ColorScheme.TextSecondary
            };
            grpParams.Controls.Add(lblDesc);

            panel.Controls.Add(grpParams);

            return panel;
        }

        // ===== FEEDBACK PANEL =====

        private Panel CreateFeedbackPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "📊 LIVE FEEDBACK",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Success
            };
            panel.Controls.Add(lblTitle);

            _feedbackPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                Padding = new Padding(20)
            };

            // ===== 1. DECISION LABEL =====
            _lblDecision = new Label
            {
                Text = "⏸️ STANDBY\nWaiting to start...",
                Location = new Point(20, 20),
                Size = new Size(_feedbackPanel.Width - 40, 80),
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = ColorScheme.Warning,
                TextAlign = ContentAlignment.MiddleCenter,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _feedbackPanel.Controls.Add(_lblDecision);

            // ===== 2. SENSOR VALUES LABEL (ĐÃ BỎ US_FRONT) =====
            _lblSensorValues = new Label
            {
                Text = "Sensor Values:\n" +
                       "LDR Left: ---  |  LDR Right: ---\n" +
                       "US Left: ---  |  US Right: ---",
                Location = new Point(20, 120),
                Size = new Size(_feedbackPanel.Width - 40, 100),
                Font = new Font("Consolas", 11),
                ForeColor = Color.LimeGreen,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _feedbackPanel.Controls.Add(_lblSensorValues);

            // ===== 3. STATUS LABEL =====
            var lblStatus = new Label
            {
                Name = "lbl_Status",
                Text = "Status: Ready",
                Location = new Point(20, 240),
                Size = new Size(_feedbackPanel.Width - 40, 40),
                Font = new Font("Segoe UI", 12),
                ForeColor = ColorScheme.TextSecondary,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _feedbackPanel.Controls.Add(lblStatus);

            // ===== 4. SENSOR STATUS LABEL (ĐÃ BỎ FRONT) =====
            var lblSensorStatus = new Label
            {
                Name = "lblSensorStatus",
                Text = "Sensor Status:\nLeft: ⚪ ---  |  Right: ⚪ ---",
                Location = new Point(20, 300),
                Size = new Size(_feedbackPanel.Width - 40, 60),
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.Cyan,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _feedbackPanel.Controls.Add(lblSensorStatus);

            panel.Controls.Add(_feedbackPanel);

            return panel;
        }

        // ===== CONTROL PANEL =====

        private Panel CreateControlPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "🎬 CONTROLS",
                Dock = DockStyle.Top,
                Height = 30,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Card
            };
            panel.Controls.Add(lblTitle);

            var btnPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 40, 20, 20)
            };

            _btnStart = new Button
            {
                Text = "▶️ START AUTO PILOT",
                Location = new Point(50, 10),
                Size = new Size(250, 60),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = ColorScheme.Success,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnStart.FlatAppearance.BorderSize = 0;
            _btnStart.Click += BtnStart_Click;
            btnPanel.Controls.Add(_btnStart);

            _btnPause = new Button
            {
                Text = "⏸️ PAUSE",
                Location = new Point(320, 10),
                Size = new Size(200, 60),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = ColorScheme.Warning,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            _btnPause.FlatAppearance.BorderSize = 0;
            _btnPause.Click += BtnPause_Click;
            btnPanel.Controls.Add(_btnPause);

            _btnStop = new Button
            {
                Text = "🛑 STOP & RETURN",
                Location = new Point(540, 10),
                Size = new Size(250, 60),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = ColorScheme.Danger,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            _btnStop.FlatAppearance.BorderSize = 0;
            _btnStop.Click += BtnStop_Click;
            btnPanel.Controls.Add(_btnStop);

            panel.Controls.Add(btnPanel);

            return panel;
        }

        // ===== EVENT HANDLERS =====

        private void CboMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            switch (_cboMode.SelectedIndex)
            {
                case 0:
                    _currentMode = "LINE_FOLLOWER";
                    _lblThreshold.Text = "Threshold: 1000 (LDR diff)";
                    break;
                case 1:
                    _currentMode = "OBSTACLE_AVOIDANCE";
                    _lblThreshold.Text = "Safe Distance: 300mm";
                    _trkThreshold.Minimum = 200;
                    _trkThreshold.Maximum = 1000;
                    _trkThreshold.Value = 300;
                    _autoPilotEngine.OA_SafeDistance = 300;
                    break;
                case 2:
                    _currentMode = "WALL_FOLLOWER";
                    _lblThreshold.Text = "Target Distance: 500mm";
                    _trkThreshold.Minimum = 200;
                    _trkThreshold.Maximum = 1000;
                    _trkThreshold.Value = 500;
                    _autoPilotEngine.WF_TargetDistance = 500;
                    break;
            }

            _logger.Info($"Mode changed to: {_currentMode}");
        }

        private void BtnStart_Click(object sender, EventArgs e)
        {
            _isRunning = true;
            _isPaused = false;

            _btnStart.Enabled = false;
            _btnPause.Enabled = true;
            _btnStop.Enabled = true;
            _cboMode.Enabled = false;

            _autoTimer.Start();

            _lblDecision.Text = $"▶️ RUNNING\n{_currentMode}";
            _lblDecision.ForeColor = ColorScheme.Success;

            _logger.Success($"Auto Pilot started: {_currentMode}");
        }

        private void BtnPause_Click(object sender, EventArgs e)
        {
            if (_isPaused)
            {
                // Resume
                _isPaused = false;
                _autoTimer.Start();
                _btnPause.Text = "⏸️ PAUSE";
                _lblDecision.ForeColor = ColorScheme.Success;
                _logger.Info("Auto Pilot resumed");
            }
            else
            {
                // Pause
                _isPaused = true;
                _autoTimer.Stop();
                _motorController.StopAll();
                _btnPause.Text = "▶️ RESUME";
                _lblDecision.Text = "⏸️ PAUSED";
                _lblDecision.ForeColor = ColorScheme.Warning;
                _logger.Warning("Auto Pilot paused");
            }
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            _isRunning = false;
            _isPaused = false;

            _autoTimer.Stop();
            _motorController.StopAll();

            _btnStart.Enabled = true;
            _btnPause.Enabled = false;
            _btnStop.Enabled = false;
            _cboMode.Enabled = true;
            _btnPause.Text = "⏸️ PAUSE";

            _lblDecision.Text = "🛑 STOPPED\nWaiting to start...";
            _lblDecision.ForeColor = ColorScheme.Danger;

            _logger.Info("Auto Pilot stopped");
        }

        // ===== TIMERS =====

        private void ReadTimer_Tick(object sender, EventArgs e)
        {
            Task.Run(() =>
            {
                int maxRetries = 2; // Retry tối đa 2 lần
                int retryCount = 0;

                while (retryCount < maxRetries)
                {
                    try
                    {
                        ushort[] irData;

                        // ⭐ Thêm timeout cho Modbus read
                        var readTask = Task.Run(() =>
                        {
                            lock (_modbusLock)
                            {
                                return _modbusManager.ReadInputRegisters(0, 33);
                            }
                        });

                        // Wait tối đa 200ms
                        if (readTask.Wait(200))
                        {
                            irData = readTask.Result;
                        }
                        else
                        {
                            throw new TimeoutException("Modbus read timeout");
                        }

                        if (irData == null || irData.Length < 33)
                        {
                            throw new Exception("Invalid data length");
                        }

                        // ===== CẬP NHẬT SENSOR DATA =====
                        lock (_sensorData)
                        {
                            _sensorData.LDR_Left = irData[10];
                            _sensorData.LDR_Right = irData[11];
                            _sensorData.LDR_Diff = _sensorData.LDR_Left - _sensorData.LDR_Right;

                            _sensorData.US_Left = irData[31];
                            _sensorData.US_Right = irData[32];

                            _sensorData.RPM_M1 = (short)irData[0] / 10.0f;
                            _sensorData.RPM_M2 = (short)irData[1] / 10.0f;
                        }

                        // ===== VALIDATE DỮ LIỆU =====
                        bool hasInvalidData = false;

                        // Ultrasonic range: 20mm - 4000mm, 0 = timeout (OK)
                        if ((_sensorData.US_Left > 0 && _sensorData.US_Left > 4000) ||
                            (_sensorData.US_Right > 0 && _sensorData.US_Right > 4000))
                        {
                            hasInvalidData = true;
                            _logger.Warning($"Invalid US data: L={_sensorData.US_Left} R={_sensorData.US_Right}");
                        }

                        // LDR range: 0 - 4095 (12-bit ADC)
                        if (_sensorData.LDR_Left > 4095 || _sensorData.LDR_Right > 4095)
                        {
                            hasInvalidData = true;
                            _logger.Warning($"Invalid LDR data: L={_sensorData.LDR_Left} R={_sensorData.LDR_Right}");
                        }

                        // ===== DEBUG LOG =====
                        if (_isRunning && !_isPaused)
                        {
                            _logger.Info($"[SENSOR] US: L={_sensorData.US_Left} R={_sensorData.US_Right} | " +
                                       $"LDR: L={_sensorData.LDR_Left} R={_sensorData.LDR_Right} Diff={_sensorData.LDR_Diff}");
                        }

                        // ===== UPDATE UI =====
                        this.Invoke((Action)(() =>
                        {
                            // Update sensor values label
                            _lblSensorValues.Text =
                                $"Sensor Values:\n" +
                                $"LDR Left: {_sensorData.LDR_Left}  |  LDR Right: {_sensorData.LDR_Right}  |  Diff: {_sensorData.LDR_Diff}\n" +
                                $"US Left: {_sensorData.US_Left}mm  |  US Right: {_sensorData.US_Right}mm\n" +
                                $"RPM: M1={_sensorData.RPM_M1:F1}  M2={_sensorData.RPM_M2:F1}";

                            // Update sensor status with color coding
                            var lblStatus = _feedbackPanel.Controls["lblSensorStatus"] as Label;
                            if (lblStatus != null)
                            {
                                string leftStatus = GetSensorStatus(_sensorData.US_Left);
                                string rightStatus = GetSensorStatus(_sensorData.US_Right);

                                lblStatus.Text = $"Sensor Status:\n" +
                                                $"Left: {leftStatus}  |  Right: {rightStatus}";

                                // Đổi màu label nếu có dữ liệu không hợp lệ
                                lblStatus.ForeColor = hasInvalidData ? Color.Red : Color.Cyan;
                            }
                        }));

                        // ✅ Success - break retry loop
                        break;
                    }
                    catch (TimeoutException tex)
                    {
                        retryCount++;
                        _logger.Warning($"ReadTimer timeout (attempt {retryCount}/{maxRetries}): {tex.Message}");

                        if (retryCount >= maxRetries)
                        {
                            this.Invoke((Action)(() =>
                            {
                                _lblSensorValues.Text = "⚠️ MODBUS TIMEOUT - Retrying...";
                                _lblSensorValues.ForeColor = Color.Orange;
                            }));
                        }
                        else
                        {
                            Thread.Sleep(20); // Wait 20ms trước khi retry
                        }
                    }
                    catch (Exception ex)
                    {
                        retryCount++;
                        _logger.Error($"ReadTimer error (attempt {retryCount}/{maxRetries}): {ex.Message}");

                        if (retryCount >= maxRetries)
                        {
                            // Nếu lỗi Modbus → có thể mất kết nối
                            if (ex.Message.Contains("Modbus") || ex.Message.Contains("timeout"))
                            {
                                this.Invoke((Action)(() =>
                                {
                                    _lblSensorValues.Text = "⚠️ MODBUS ERROR - Check connection!";
                                    _lblSensorValues.ForeColor = Color.Red;
                                }));
                            }
                        }
                        else
                        {
                            Thread.Sleep(20);
                        }
                    }
                }
            });
        }

        private void AutoTimer_Tick(object sender, EventArgs e)
        {
            if (!_isRunning || _isPaused) return;

            try
            {
                // Safety check first
                /*      if (!_autoPilotEngine.SafetyCheck(_sensorData))
                      {
                          BtnStop_Click(null, null);
                          return;
                      }     */

                // Execute auto pilot algorithm
                switch (_currentMode)
                {
                    case "LINE_FOLLOWER":
                        _autoPilotEngine.LineFollower(_sensorData);
                        break;

                    case "OBSTACLE_AVOIDANCE":
                        _autoPilotEngine.ObstacleAvoidance(_sensorData);
                        break;

                    case "WALL_FOLLOWER":
                        _autoPilotEngine.WallFollowerLeft(_sensorData);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Auto pilot error: {ex.Message}");
                BtnStop_Click(null, null);
            }
        }

        private void OnAutoPilotDecision(object sender, AutoPilotDecisionEventArgs e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((Action)(() => OnAutoPilotDecision(sender, e)));
                return;
            }

            _lblDecision.Text = $"▶️ {e.Mode}\n{e.Decision}";

            var statusLabel = _feedbackPanel.Controls["lbl_Status"] as Label;
            if (statusLabel != null)
            {
                statusLabel.Text = $"Status: Active | Speeds: L={e.LeftSpeed} R={e.RightSpeed}";
            }
        }
        // ===== HELPER METHODS =====

        private string GetSensorStatus(ushort distance)
        {
            if (distance == 0)
                return "⚠️ TIMEOUT";
            else if (distance < 300)
                return $"🔴 {distance}mm";
            else if (distance < 800)
                return $"🟡 {distance}mm";
            else
                return $"🟢 {distance}mm";
        }

        private void FrmAutoPilot_FormClosing(object sender, FormClosingEventArgs e)
        {
            _isRunning = false;
            _readTimer?.Stop();
            _readTimer?.Dispose();
            _autoTimer?.Stop();
            _autoTimer?.Dispose();
            _motorController?.StopAll();
        }
    }
}