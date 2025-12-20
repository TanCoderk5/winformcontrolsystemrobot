using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using RobotControlSystem.Core;
using RobotControlSystem.Utils;

namespace RobotControlSystem.Forms
{
    public partial class FrmManualControl : Form
    {
        private ModbusManager _modbusManager;
        private MotorController _motorController;
        private SensorData _sensorData;
        private Logger _logger;

        private System.Windows.Forms.Timer _readTimer;
        private System.Windows.Forms.Timer _radarTimer;

        private HashSet<Keys> _keysPressed = new HashSet<Keys>();
        private readonly object _modbusLock = new object();

        // Sensor data cache
        private ushort _usFront = 0, _usLeft = 0, _usRight = 0;
        private float _radarAngle = 0f;

        // Control parameters
        private int _maxSpeed = 200;
        private int _turnRate = 180;
        private bool _emergencyStop = false;

        // UI Components
        private Panel _radarPanel;
        private TrackBar _speedSlider;
        private TrackBar _turnSlider;
        private Label _lblSpeed, _lblTurn;
        private Label _lblRPM1, _lblRPM2, _lblEnc1, _lblEnc2;
        private Label _lblUSF, _lblUSL, _lblUSR;
        private Label _lblLDR1, _lblLDR2;
        private Label _lblPitch, _lblRoll, _lblHeading;
        private Button _btnEmergency;
        private ProgressBar _progBattery;
        private Label _lblBattery;
        private Label _lblRadarStatus; // Thêm status label

        public FrmManualControl(ModbusManager modbusManager, MotorController motorController,
                                SensorData sensorData, Logger logger)
        {
            InitializeComponent();

            _modbusManager = modbusManager;
            _motorController = motorController;
            _sensorData = sensorData;
            _logger = logger;
        }

        private void FrmManualControl_Load(object sender, EventArgs e)
        {
            this.BackColor = ColorScheme.Background;
            this.Dock = DockStyle.Fill;
            this.KeyPreview = true;
            this.KeyDown += FrmManualControl_KeyDown;
            this.KeyUp += FrmManualControl_KeyUp;

            CreateUI();

            _readTimer = new System.Windows.Forms.Timer();
            _readTimer.Interval = 100;
            _readTimer.Tick += Timer_Tick;
            _readTimer.Start();

            _radarTimer = new System.Windows.Forms.Timer();
            _radarTimer.Interval = 50;
            _radarTimer.Tick += (s, ev) => {
                _radarAngle += 3f; // Giảm tốc độ quét
                if (_radarAngle >= 360f) _radarAngle = 0f;
                _radarPanel?.Invalidate();
            };
            _radarTimer.Start();

            _motorController.ScaleM3 = 1.25f;
            _logger.Info($"Motor scales applied: {_motorController.GetScaleInfo()}");
            _logger.Info("Manual Control initialized");
        }

        private void CreateUI()
        {
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(10),
                BackColor = ColorScheme.Background
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350F));

            mainLayout.Controls.Add(CreateLeftPanel(), 0, 0);
            mainLayout.Controls.Add(CreateCenterPanel(), 1, 0);
            mainLayout.Controls.Add(CreateRightPanel(), 2, 0);

            this.Controls.Add(mainLayout);
        }

        private Panel CreateLeftPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            int y = 10;

            var title = CreateTitle("🎮 CONTROL PANEL", ColorScheme.Primary);
            title.Location = new Point(10, y);
            panel.Controls.Add(title);
            y += 50;

            var dpadPanel = new Panel
            {
                Location = new Point(10, y),
                Size = new Size(330, 250),
                BackColor = ColorScheme.Card
            };
            CreateDPad(dpadPanel);
            panel.Controls.Add(dpadPanel);
            y += 260;

            var speedTitle = CreateSectionTitle("⚡ SPEED CONTROL");
            speedTitle.Location = new Point(10, y);
            panel.Controls.Add(speedTitle);
            y += 35;

            _lblSpeed = new Label
            {
                Text = $"Max Speed: {_maxSpeed}",
                Location = new Point(20, y),
                Size = new Size(200, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(_lblSpeed);
            y += 30;

            _speedSlider = new TrackBar
            {
                Location = new Point(20, y),
                Size = new Size(310, 45),
                Minimum = 50,
                Maximum = 255,
                Value = _maxSpeed,
                TickFrequency = 25
            };
            _speedSlider.ValueChanged += (s, e) => {
                _maxSpeed = _speedSlider.Value;
                _lblSpeed.Text = $"Max Speed: {_maxSpeed}";
            };
            panel.Controls.Add(_speedSlider);
            y += 60;

            var turnTitle = CreateSectionTitle("🔄 TURN RATE");
            turnTitle.Location = new Point(10, y);
            panel.Controls.Add(turnTitle);
            y += 35;

            _lblTurn = new Label
            {
                Text = $"Turn Rate: {_turnRate}",
                Location = new Point(20, y),
                Size = new Size(200, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(_lblTurn);
            y += 30;

            _turnSlider = new TrackBar
            {
                Location = new Point(20, y),
                Size = new Size(310, 45),
                Minimum = 100,
                Maximum = 255,
                Value = _turnRate,
                TickFrequency = 25
            };
            _turnSlider.ValueChanged += (s, e) => {
                _turnRate = _turnSlider.Value;
                _lblTurn.Text = $"Turn Rate: {_turnRate}";
            };
            panel.Controls.Add(_turnSlider);
            y += 60;

            _btnEmergency = new Button
            {
                Text = "🛑 EMERGENCY STOP",
                Location = new Point(20, y),
                Size = new Size(310, 60),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = ColorScheme.Danger,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnEmergency.FlatAppearance.BorderSize = 0;
            _btnEmergency.Click += (s, e) => {
                _emergencyStop = true;
                _motorController.StopAll();
                _logger.Warning("EMERGENCY STOP!");
                _btnEmergency.BackColor = Color.Red;
                Task.Run(async () => {
                    await Task.Delay(1000);
                    this.Invoke((Action)(() => {
                        _btnEmergency.BackColor = ColorScheme.Danger;
                        _emergencyStop = false;
                    }));
                });
            };
            panel.Controls.Add(_btnEmergency);

            return panel;
        }

        private void CreateDPad(Panel panel)
        {
            int w = panel.Width, h = panel.Height;
            int btnW = 80, btnH = 60;
            int centerX = (w - btnW) / 2;
            int centerY = (h - btnH) / 2;

            var btnUp = CreateDPadButton("⬆️\nFWD", centerX, 20, btnW, btnH, ColorScheme.Button.Forward);
            btnUp.MouseDown += (s, e) => SendDirectionCommand("FORWARD");
            btnUp.MouseUp += (s, e) => _motorController.StopAll();
            panel.Controls.Add(btnUp);

            var btnDown = CreateDPadButton("⬇️\nBACK", centerX, h - btnH - 20, btnW, btnH, ColorScheme.Button.Backward);
            btnDown.MouseDown += (s, e) => SendDirectionCommand("BACK");
            btnDown.MouseUp += (s, e) => _motorController.StopAll();
            panel.Controls.Add(btnDown);

            var btnLeft = CreateDPadButton("⬅️\nLEFT", 20, centerY, btnW, btnH, ColorScheme.Button.Left);
            btnLeft.MouseDown += (s, e) => SendDirectionCommand("LEFT");
            btnLeft.MouseUp += (s, e) => _motorController.StopAll();
            panel.Controls.Add(btnLeft);

            var btnRight = CreateDPadButton("➡️\nRIGHT", w - btnW - 20, centerY, btnW, btnH, ColorScheme.Button.Right);
            btnRight.MouseDown += (s, e) => SendDirectionCommand("RIGHT");
            btnRight.MouseUp += (s, e) => _motorController.StopAll();
            panel.Controls.Add(btnRight);

            var btnCenter = CreateDPadButton("⏹️\nSTOP", centerX, centerY, btnW, btnH, ColorScheme.Button.Stop);
            btnCenter.Click += (s, e) => _motorController.StopAll();
            panel.Controls.Add(btnCenter);

            var lblHint = new Label
            {
                Text = "💡 W/A/S/D or Arrow Keys\nSpace = Emergency Stop",
                Font = new Font("Segoe UI", 8, FontStyle.Italic),
                ForeColor = ColorScheme.TextSecondary,
                Location = new Point(10, h - 45),
                Size = new Size(w - 20, 40),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Hover
            };
            panel.Controls.Add(lblHint);
        }

        private Button CreateDPadButton(string text, int x, int y, int w, int h, Color color)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = color,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private Panel CreateCenterPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            int y = 10;

            // Title với status badge
            var headerPanel = new Panel
            {
                Location = new Point(10, y),
                Size = new Size(panel.Width - 40, 50),
                BackColor = ColorScheme.Purple
            };

            var title = new Label
            {
                Text = "🤖 ROBOT RADAR",
                Location = new Point(10, 10),
                Size = new Size(200, 30),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft
            };
            headerPanel.Controls.Add(title);

            _lblRadarStatus = new Label
            {
                Text = "🟢 CLEAR",
                Location = new Point(headerPanel.Width - 110, 10),
                Size = new Size(100, 30),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = ColorScheme.Success,
                BackColor = Color.FromArgb(20, 83, 45), // #14532d
                TextAlign = ContentAlignment.MiddleCenter
            };
            headerPanel.Controls.Add(_lblRadarStatus);

            panel.Controls.Add(headerPanel);
            y += 60;

            // Battery status
            var batteryPanel = new Panel
            {
                Location = new Point(10, y),
                Size = new Size(panel.Width - 40, 60),
                BackColor = ColorScheme.Card
            };
            CreateBatteryStatus(batteryPanel);
            panel.Controls.Add(batteryPanel);
            y += 70;

            // Radar panel - NÀY LÀ PHẦN QUAN TRỌNG
            _radarPanel = new Panel
            {
                Location = new Point(10, y),
                Size = new Size(panel.Width - 40, panel.Height - y - 130), // Để chỗ cho sensor cards
                BackColor = Color.FromArgb(10, 14, 26), // #0a0e1a
                BorderStyle = BorderStyle.FixedSingle
            };
            _radarPanel.Paint += DrawRadar;
            panel.Controls.Add(_radarPanel);
            y += _radarPanel.Height + 10;

            // Sensor cards ở dưới radar
            var sensorCardsPanel = new TableLayoutPanel
            {
                Location = new Point(10, y),
                Size = new Size(panel.Width - 40, 110),
                ColumnCount = 3,
                RowCount = 1,
                BackColor = ColorScheme.Panel
            };
            sensorCardsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            sensorCardsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            sensorCardsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

            sensorCardsPanel.Controls.Add(CreateSensorCard("LEFT", "⬅️", ref _lblUSL), 0, 0);   // ⭐ Trái
            sensorCardsPanel.Controls.Add(CreateSensorCard("FRONT", "⬆️", ref _lblUSF), 1, 0);  // ⭐ Giữa
            sensorCardsPanel.Controls.Add(CreateSensorCard("RIGHT", "➡️", ref _lblUSR), 2, 0);  // ⭐ Phải

            panel.Controls.Add(sensorCardsPanel);

            return panel;
        }

        private Panel CreateSensorCard(string label, string icon, ref Label valueLabel)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Card,
                Margin = new Padding(3),
                Padding = new Padding(8)
            };

            var lblName = new Label
            {
                Text = label,
                Location = new Point(8, 5),
                Size = new Size(80, 20),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            card.Controls.Add(lblName);

            var lblIcon = new Label
            {
                Text = icon,
                Location = new Point(card.Width - 35, 5),
                Size = new Size(30, 20),
                Font = new Font("Segoe UI", 14),
                TextAlign = ContentAlignment.TopRight
            };
            card.Controls.Add(lblIcon);

            valueLabel = new Label
            {
                Text = "CLEAR",
                Location = new Point(8, 30),
                Size = new Size(card.Width - 16, 30),
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.LimeGreen,
                TextAlign = ContentAlignment.MiddleLeft
            };
            card.Controls.Add(valueLabel);

            var lblHint = new Label
            {
                Text = "No obstacle",
                Location = new Point(8, 65),
                Size = new Size(card.Width - 16, 20),
                Font = new Font("Segoe UI", 8),
                ForeColor = ColorScheme.TextSecondary
            };
            card.Controls.Add(lblHint);

            return card;
        }

        private void CreateBatteryStatus(Panel panel)
        {
            var lblTitle = new Label
            {
                Text = "🔋 BATTERY",
                Location = new Point(10, 5),
                Size = new Size(150, 25),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblTitle);

            _progBattery = new ProgressBar
            {
                Location = new Point(10, 30),
                Size = new Size(panel.Width - 150, 20),
                Minimum = 0,
                Maximum = 100,
                Value = 85
            };
            panel.Controls.Add(_progBattery);

            _lblBattery = new Label
            {
                Text = "85%",
                Location = new Point(panel.Width - 130, 28),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.Success,
                TextAlign = ContentAlignment.MiddleRight
            };
            panel.Controls.Add(_lblBattery);
        }

        private Panel CreateRightPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10),
                AutoScroll = true
            };

            int y = 10;

            var title = CreateTitle("📊 SENSOR DATA", ColorScheme.Danger);
            title.Location = new Point(10, y);
            panel.Controls.Add(title);
            y += 50;

            AddSectionHeader(panel, "⚙️ MOTOR & ENCODER", ref y, ColorScheme.Primary);
            _lblRPM1 = AddDataRow(panel, "RPM M1:", "0.0", ref y);
            _lblRPM2 = AddDataRow(panel, "RPM M2:", "0.0", ref y);
            _lblEnc1 = AddDataRow(panel, "Encoder 1:", "0", ref y);
            _lblEnc2 = AddDataRow(panel, "Encoder 2:", "0", ref y);
            y += 10;

            AddSectionHeader(panel, "💡 LIGHT SENSORS", ref y, ColorScheme.Warning);
            _lblLDR1 = AddDataRow(panel, "LDR Left:", "0", ref y);
            _lblLDR2 = AddDataRow(panel, "LDR Right:", "0", ref y);
            y += 10;

            AddSectionHeader(panel, "🧭 IMU", ref y, ColorScheme.Purple);
            _lblPitch = AddDataRow(panel, "Pitch:", "0°", ref y);
            _lblRoll = AddDataRow(panel, "Roll:", "0°", ref y);
            _lblHeading = AddDataRow(panel, "Heading:", "0°", ref y);

            return panel;
        }

        private Label CreateTitle(string text, Color bgColor)
        {
            return new Label
            {
                Text = text,
                Size = new Size(330, 40),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = bgColor,
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter
            };
        }

        private Label CreateSectionTitle(string text)
        {
            return new Label
            {
                Text = text,
                Size = new Size(310, 30),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Hover,
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0)
            };
        }

        private void AddSectionHeader(Panel panel, string text, ref int y, Color color)
        {
            var lbl = new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                Location = new Point(10, y),
                Size = new Size(330, 30),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = color,
                ForeColor = Color.White,
                Padding = new Padding(10, 0, 0, 0)
            };
            panel.Controls.Add(lbl);
            y += 35;
        }

        private Label AddDataRow(Panel panel, string label, string defaultValue, ref int y)
        {
            var lblName = new Label
            {
                Text = label,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Location = new Point(20, y),
                Size = new Size(120, 25),
                ForeColor = ColorScheme.TextSecondary
            };
            panel.Controls.Add(lblName);

            var lblValue = new Label
            {
                Text = defaultValue,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextAccent,
                Location = new Point(150, y),
                Size = new Size(180, 25),
                TextAlign = ContentAlignment.MiddleRight
            };
            panel.Controls.Add(lblValue);

            y += 30;
            return lblValue;
        }

        private void FrmManualControl_KeyDown(object sender, KeyEventArgs e)
        {
            if (_emergencyStop || _keysPressed.Contains(e.KeyCode)) return;

            _keysPressed.Add(e.KeyCode);

            switch (e.KeyCode)
            {
                case Keys.W:
                case Keys.Up:
                    SendDirectionCommand("FORWARD");
                    break;
                case Keys.S:
                case Keys.Down:
                    SendDirectionCommand("BACK");
                    break;
                case Keys.A:
                case Keys.Left:
                    SendDirectionCommand("LEFT");
                    break;
                case Keys.D:
                case Keys.Right:
                    SendDirectionCommand("RIGHT");
                    break;
                case Keys.Space:
                    _btnEmergency.PerformClick();
                    break;
            }
            e.Handled = true;
        }

        private void FrmManualControl_KeyUp(object sender, KeyEventArgs e)
        {
            if (!_keysPressed.Contains(e.KeyCode)) return;
            _keysPressed.Remove(e.KeyCode);

            if (e.KeyCode == Keys.W || e.KeyCode == Keys.Up ||
                e.KeyCode == Keys.S || e.KeyCode == Keys.Down ||
                e.KeyCode == Keys.A || e.KeyCode == Keys.Left ||
                e.KeyCode == Keys.D || e.KeyCode == Keys.Right)
            {
                if (!_emergencyStop)
                    _motorController.StopAll();
            }
            e.Handled = true;
        }

        private void SendDirectionCommand(string direction)
        {
            if (_emergencyStop) return;

            switch (direction)
            {
                case "FORWARD":
                    _motorController.MoveForward(_maxSpeed);
                    break;
                case "BACK":
                    _motorController.MoveBackward(_maxSpeed);
                    break;
                case "LEFT":
                    _motorController.TurnRight(_turnRate);
                    break;
                case "RIGHT":
                    _motorController.TurnLeft(_turnRate);
                    break;
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            Task.Run(() =>
            {
                try
                {
                    ushort[] irData;
                    lock (_modbusLock)
                    {
                        irData = _modbusManager.ReadInputRegisters(0, 33);
                    }

                    if (irData == null || irData.Length < 33) return;

                    this.Invoke((Action)(() =>
                    {
                        _usFront = irData[33];
                        _usLeft = irData[31];
                        _usRight = irData[32];

                        // Update sensor cards
                        UpdateSensorCard(_lblUSF, _usFront);
                        UpdateSensorCard(_lblUSL, _usLeft);
                        UpdateSensorCard(_lblUSR, _usRight);

                        _lblLDR1.Text = $"{irData[10]}";
                        _lblLDR2.Text = $"{irData[11]}";

                        float rpm1 = (short)irData[0] / 10.0f;
                        float rpm2 = (short)irData[1] / 10.0f;
                        _lblRPM1.Text = $"{rpm1:F1} RPM";
                        _lblRPM2.Text = $"{rpm2:F1} RPM";

                        long enc1 = ((long)irData[5] << 16) | irData[4];
                        long enc2 = ((long)irData[7] << 16) | irData[6];
                        _lblEnc1.Text = $"{enc1}";
                        _lblEnc2.Text = $"{enc2}";

                        short ax = (short)irData[20];
                        short ay = (short)irData[21];
                        short az = (short)irData[22];
                        short mx = (short)irData[23];
                        short my = (short)irData[24];

                        double pitch = MathHelper.CalculatePitch(ax, ay, az);
                        double roll = MathHelper.CalculateRoll(ax, az);
                        double heading = MathHelper.CalculateHeading(mx, my);

                        _lblPitch.Text = $"{pitch:F1}°";
                        _lblRoll.Text = $"{roll:F1}°";
                        _lblHeading.Text = $"{heading:F0}°";

                        float avgRpm = Math.Abs(rpm1 + rpm2) / 2.0f;
                        int batteryPercent = Math.Max(20, 100 - (int)(avgRpm / 10));
                        _progBattery.Value = Math.Min(100, batteryPercent);
                        _lblBattery.Text = $"{batteryPercent}%";
                        _lblBattery.ForeColor = ColorScheme.GetColorByPercent(batteryPercent);

                        // Update radar status
                        UpdateRadarStatus();

                        _radarPanel.Invalidate();
                    }));
                }
                catch { }
            });
        }

        private void UpdateSensorCard(Label valueLabel, ushort distance)
        {
            if (distance == 0)
            {
                valueLabel.Text = "CLEAR";
                valueLabel.ForeColor = Color.Gray;
                valueLabel.Parent.BackColor = ColorScheme.Card;
            }
            else if (distance < 300)
            {
                valueLabel.Text = $"{distance}mm";
                valueLabel.ForeColor = Color.FromArgb(239, 68, 68); // Red
                valueLabel.Parent.BackColor = Color.FromArgb(127, 29, 29);
            }
            else if (distance < 800)
            {
                valueLabel.Text = $"{distance}mm";
                valueLabel.ForeColor = Color.FromArgb(251, 191, 36); // Yellow
                valueLabel.Parent.BackColor = Color.FromArgb(113, 63, 18);
            }
            else
            {
                valueLabel.Text = $"{distance}mm";
                valueLabel.ForeColor = Color.FromArgb(74, 222, 128); // Green
                valueLabel.Parent.BackColor = Color.FromArgb(20, 83, 45);
            }
        }

        private void UpdateRadarStatus()
        {
            bool dangerZone = (_usFront > 0 && _usFront < 300) ||
                             (_usLeft > 0 && _usLeft < 300) ||
                             (_usRight > 0 && _usRight < 300);

            bool warningZone = (_usFront > 0 && _usFront < 800) ||
                              (_usLeft > 0 && _usLeft < 800) ||
                              (_usRight > 0 && _usRight < 800);

            if (dangerZone)
            {
                _lblRadarStatus.Text = "🔴 DANGER";
                _lblRadarStatus.ForeColor = Color.FromArgb(239, 68, 68);
                _lblRadarStatus.BackColor = Color.FromArgb(127, 29, 29);
            }
            else if (warningZone)
            {
                _lblRadarStatus.Text = "🟡 WARNING";
                _lblRadarStatus.ForeColor = Color.FromArgb(251, 191, 36);
                _lblRadarStatus.BackColor = Color.FromArgb(113, 63, 18);
            }
            else
            {
                _lblRadarStatus.Text = "🟢 CLEAR";
                _lblRadarStatus.ForeColor = Color.FromArgb(74, 222, 128);
                _lblRadarStatus.BackColor = Color.FromArgb(20, 83, 45);
            }
        }

        private void DrawRadar(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = ((Panel)sender).ClientRectangle;
            g.Clear(Color.FromArgb(10, 14, 26)); // #0a0e1a

            int centerX = rect.Width / 2;
            int centerY = rect.Height - 40;
            int maxRadius = Math.Min(rect.Width, rect.Height - 80) / 2;
            const int MAX_RANGE = 2000;

            // Draw grid circles
            using (Pen gridPen = new Pen(Color.FromArgb(26, 58, 42), 1)) // #1a3a2a
            {
                for (int i = 1; i <= 4; i++)
                {
                    int r = maxRadius * i / 4;
                    g.DrawArc(gridPen, centerX - r, centerY - r, r * 2, r * 2, 180, 180);

                    // Distance labels
                    g.DrawString($"{i * 500}mm", new Font("Consolas", 8),
                                new SolidBrush(Color.FromArgb(74, 222, 128)),
                                centerX + 3, centerY - r);
                }
            }

            // Draw angle lines (-30°, 0°, 30°)
            using (Pen linePen = new Pen(Color.FromArgb(26, 58, 42), 1))
            {
                // Center line (0°)
                g.DrawLine(linePen, centerX, centerY, centerX, centerY - maxRadius);

                // Left line (-30°)
                int leftX = centerX - (int)(maxRadius * Math.Cos(30 * Math.PI / 180));
                int leftY = centerY - (int)(maxRadius * Math.Sin(30 * Math.PI / 180));
                g.DrawLine(linePen, centerX, centerY, leftX, leftY);

                // Right line (30°)
                int rightX = centerX + (int)(maxRadius * Math.Cos(30 * Math.PI / 180));
                int rightY = centerY - (int)(maxRadius * Math.Sin(30 * Math.PI / 180));
                g.DrawLine(linePen, centerX, centerY, rightX, rightY);
            }

            // Draw scanning line with gradient
            int scanX = centerX + (int)(maxRadius * Math.Sin(_radarAngle * Math.PI / 180));
            int scanY = centerY - (int)(maxRadius * Math.Cos(_radarAngle * Math.PI / 180));

            using (LinearGradientBrush scanBrush = new LinearGradientBrush(
                new Point(centerX, centerY),
                new Point(scanX, scanY),
                Color.FromArgb(200, 74, 222, 128),
                Color.FromArgb(0, 74, 222, 128)))
            {
                using (Pen scanPen = new Pen(scanBrush, 2))
                {
                    g.DrawLine(scanPen, centerX, centerY, scanX, scanY);
                }
            }

            // Draw obstacles
            // Front (GPIO32) = 0° (trước mặt)
            // Left (GPIO34) = -30° (bên trái robot)
            // Right (GPIO39) = +30° (bên phải robot)
            DrawObstacle(g, _usFront, 0, "FRONT", centerX, centerY, maxRadius, MAX_RANGE, Color.FromArgb(239, 68, 68));
            DrawObstacle(g, _usLeft, -30, "LEFT", centerX, centerY, maxRadius, MAX_RANGE, Color.FromArgb(249, 115, 22));
            DrawObstacle(g, _usRight, 30, "RIGHT", centerX, centerY, maxRadius, MAX_RANGE, Color.FromArgb(249, 115, 22));

            // Draw robot at center
            using (SolidBrush robotBrush = new SolidBrush(Color.FromArgb(59, 130, 246)))
            {
                g.FillEllipse(robotBrush, centerX - 16, centerY - 16, 32, 32);
            }

            using (Pen robotPen = new Pen(Color.FromArgb(74, 222, 128), 2))
            {
                g.DrawEllipse(robotPen, centerX - 16, centerY - 16, 32, 32);
            }

            // Direction arrow
            using (SolidBrush arrowBrush = new SolidBrush(Color.FromArgb(251, 191, 36)))
            {
                Point[] arrowPoints = new Point[]
                {
                    new Point(centerX, centerY - 24),
                    new Point(centerX - 6, centerY - 12),
                    new Point(centerX + 6, centerY - 12)
                };
                g.FillPolygon(arrowBrush, arrowPoints);
            }

            // Status text at top
            string statusText = "🟢 CLEAR";
            Color statusColor = Color.FromArgb(74, 222, 128);

            if ((_usFront > 0 && _usFront < 300) || (_usLeft > 0 && _usLeft < 300) || (_usRight > 0 && _usRight < 300))
            {
                statusText = "🔴 DANGER!";
                statusColor = Color.FromArgb(239, 68, 68);
            }
            else if ((_usFront > 0 && _usFront < 800) || (_usLeft > 0 && _usLeft < 800) || (_usRight > 0 && _usRight < 800))
            {
                statusText = "🟡 WARNING";
                statusColor = Color.FromArgb(251, 191, 36);
            }

            using (Font statusFont = new Font("Segoe UI", 14, FontStyle.Bold))
            using (SolidBrush statusBrush = new SolidBrush(statusColor))
            {
                SizeF textSize = g.MeasureString(statusText, statusFont);
                g.DrawString(statusText, statusFont, statusBrush,
                           (rect.Width - textSize.Width) / 2, 20);
            }
        }

        private void DrawObstacle(Graphics g, ushort distance, int angle, string label,
                                 int centerX, int centerY, int maxRadius, int maxRange, Color color)
        {
            if (distance == 0 || distance > maxRange) return;

            float ratio = (float)distance / maxRange;
            int r = (int)(maxRadius * ratio);
            double rad = (angle - 90) * Math.PI / 180;
            int x = centerX + (int)(r * Math.Cos(rad));
            int y = centerY + (int)(r * Math.Sin(rad));

            // Draw obstacle dot
            using (SolidBrush obsBrush = new SolidBrush(color))
            {
                g.FillEllipse(obsBrush, x - 6, y - 6, 12, 12);
            }

            // Glow effect
            using (Pen glowPen = new Pen(Color.FromArgb(150, color), 2))
            {
                g.DrawEllipse(glowPen, x - 10, y - 10, 20, 20);
            }

            // Distance label
            using (Font distFont = new Font("Consolas", 9, FontStyle.Bold))
            using (SolidBrush distBrush = new SolidBrush(Color.FromArgb(251, 191, 36)))
            {
                g.DrawString($"{distance}mm", distFont, distBrush, x + 12, y - 3);
            }

            // Sensor label
            using (Font labelFont = new Font("Consolas", 7))
            using (SolidBrush labelBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                g.DrawString(label, labelFont, labelBrush, x + 12, y + 8);
            }
        }

        private void FrmManualControl_FormClosing(object sender, FormClosingEventArgs e)
        {
            _readTimer?.Stop();
            _readTimer?.Dispose();
            _radarTimer?.Stop();
            _radarTimer?.Dispose();
        }
    }
}