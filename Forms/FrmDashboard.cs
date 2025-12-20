using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using RobotControlSystem.Core;
using RobotControlSystem.Utils;

namespace RobotControlSystem.Forms
{
    public partial class FrmDashboard : Form
    {
        private ModbusManager _modbusManager;
        private SensorData _sensorData;
        private Logger _logger;

        // UI Components
        private ProgressBar _progBattery;
        private Label _lblBatteryPercent;
        private Label _lblBatteryVoltage;
        private Label _lblWiFiStatus;
        private Label _lblModbusStatus;
        private Label _lblEnableStatus;
        private Label _lblSpeed;
        private ListBox _lstEventLog;
        private Panel _chartPanel;

        // Data for charts
        private Queue<float> _rpmM1History = new Queue<float>(100);
        private Queue<float> _rpmM2History = new Queue<float>(100);
        private Queue<int> _batteryHistory = new Queue<int>(100);

        // Timers
        private System.Windows.Forms.Timer _readTimer;
        private System.Windows.Forms.Timer _chartTimer;

        // Lock
        private readonly object _modbusLock = new object();

        public FrmDashboard(ModbusManager modbusManager, SensorData sensorData, Logger logger)
        {
            InitializeComponent();

            _modbusManager = modbusManager;
            _sensorData = sensorData;
            _logger = logger;
        }

        private void FrmDashboard_Load(object sender, EventArgs e)
        {
            this.BackColor = ColorScheme.Background;
            this.Dock = DockStyle.Fill;

            CreateUI();

            // Start timers
            _readTimer = new System.Windows.Forms.Timer();
            _readTimer.Interval = 200; // 200ms
            _readTimer.Tick += ReadTimer_Tick;
            _readTimer.Start();

            _chartTimer = new System.Windows.Forms.Timer();
            _chartTimer.Interval = 50; // 50ms for smooth animation
            _chartTimer.Tick += (s, ev) => _chartPanel?.Invalidate();
            _chartTimer.Start();

            AddEventLog("Dashboard initialized", Color.LimeGreen);
        }

        private void CreateUI()
        {
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 3,
                Padding = new Padding(10),
                BackColor = ColorScheme.Background
            };

            // Column styles: 30% | 40% | 30%
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            // Row styles: 30% | 50% | 20%
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));

            // Row 0
            mainLayout.Controls.Add(CreateBatteryPanel(), 0, 0);
            mainLayout.Controls.Add(CreateStatusPanel(), 1, 0);
            mainLayout.Controls.Add(CreateSpeedPanel(), 2, 0);

            // Row 1
            mainLayout.Controls.Add(CreateQuickActionsPanel(), 0, 1);
            mainLayout.Controls.Add(CreateChartPanel(), 1, 1);
            mainLayout.Controls.Add(CreateSensorSummaryPanel(), 2, 1);

            // Row 2
            var eventPanel = CreateEventLogPanel();
            mainLayout.SetColumnSpan(eventPanel, 3);
            mainLayout.Controls.Add(eventPanel, 0, 2);

            this.Controls.Add(mainLayout);
        }

        // ===== BATTERY PANEL =====

        private Panel CreateBatteryPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "🔋 BATTERY",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Success
            };
            panel.Controls.Add(lblTitle);

            var container = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 50, 20, 20)
            };

            _progBattery = new ProgressBar
            {
                Location = new Point(20, 20),
                Size = new Size(container.Width - 40, 40),
                Minimum = 0,
                Maximum = 100,
                Value = 85,
                Style = ProgressBarStyle.Continuous,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            container.Controls.Add(_progBattery);

            _lblBatteryPercent = new Label
            {
                Text = "85%",
                Location = new Point(20, 70),
                Size = new Size(container.Width - 40, 40),
                Font = new Font("Segoe UI", 24, FontStyle.Bold),
                ForeColor = ColorScheme.Success,
                TextAlign = ContentAlignment.MiddleCenter,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            container.Controls.Add(_lblBatteryPercent);

            _lblBatteryVoltage = new Label
            {
                Text = "8.4V",
                Location = new Point(20, 120),
                Size = new Size(container.Width - 40, 30),
                Font = new Font("Segoe UI", 12),
                ForeColor = ColorScheme.TextSecondary,
                TextAlign = ContentAlignment.MiddleCenter,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            container.Controls.Add(_lblBatteryVoltage);

            panel.Controls.Add(container);
            return panel;
        }

        // ===== STATUS PANEL =====

        private Panel CreateStatusPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "📊 SYSTEM STATUS",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Primary
            };
            panel.Controls.Add(lblTitle);

            var container = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 50, 20, 20)
            };

            int y = 20;

            _lblWiFiStatus = CreateStatusLabel("📶 WiFi:", "Connected", ColorScheme.Success, y);
            container.Controls.Add(_lblWiFiStatus);
            y += 50;

            _lblModbusStatus = CreateStatusLabel("📡 Modbus:", "OK", ColorScheme.Success, y);
            container.Controls.Add(_lblModbusStatus);
            y += 50;

            _lblEnableStatus = CreateStatusLabel("⚡ Motor:", "Enabled", ColorScheme.Success, y);
            container.Controls.Add(_lblEnableStatus);

            panel.Controls.Add(container);
            return panel;
        }

        private Label CreateStatusLabel(string prefix, string status, Color color, int y)
        {
            var lbl = new Label
            {
                Text = $"{prefix} {status}",
                Location = new Point(20, y),
                Size = new Size(350, 35),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = color,
                TextAlign = ContentAlignment.MiddleLeft
            };
            return lbl;
        }

        // ===== SPEED PANEL =====

        private Panel CreateSpeedPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "⚡ SPEED",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Warning
            };
            panel.Controls.Add(lblTitle);

            var container = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 50, 20, 20)
            };

            _lblSpeed = new Label
            {
                Text = "0\nRPM",
                Location = new Point(20, 40),
                Size = new Size(container.Width - 40, 100),
                Font = new Font("Segoe UI", 32, FontStyle.Bold),
                ForeColor = ColorScheme.TextAccent,
                TextAlign = ContentAlignment.MiddleCenter,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            container.Controls.Add(_lblSpeed);

            panel.Controls.Add(container);
            return panel;
        }

        // ===== QUICK ACTIONS PANEL =====

        private Panel CreateQuickActionsPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "🎮 QUICK ACTIONS",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Card
            };
            panel.Controls.Add(lblTitle);

            var container = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 50, 10, 10)
            };

            int y = 10;

            var btnStart = CreateActionButton("▶️ START", ColorScheme.Success, y);
            btnStart.Click += (s, e) =>
            {
                AddEventLog("System started", ColorScheme.Success);
                _logger.Success("System started from Dashboard");
            };
            container.Controls.Add(btnStart);
            y += 60;

            var btnPause = CreateActionButton("⏸️ PAUSE", ColorScheme.Warning, y);
            btnPause.Click += (s, e) =>
            {
                AddEventLog("System paused", ColorScheme.Warning);
                _logger.Warning("System paused from Dashboard");
            };
            container.Controls.Add(btnPause);
            y += 60;

            var btnStop = CreateActionButton("🛑 STOP", ColorScheme.Danger, y);
            btnStop.Click += (s, e) =>
            {
                AddEventLog("System stopped", ColorScheme.Danger);
                _logger.Info("System stopped from Dashboard");
            };
            container.Controls.Add(btnStop);
            y += 60;

            var btnHome = CreateActionButton("🏠 HOME", ColorScheme.Primary, y);
            btnHome.Click += (s, e) =>
            {
                AddEventLog("Return to home", ColorScheme.Primary);
                _logger.Info("Returning to home position");
            };
            container.Controls.Add(btnHome);

            panel.Controls.Add(container);
            return panel;
        }

        private Button CreateActionButton(string text, Color color, int y)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(10, y),
                Size = new Size(250, 50),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                BackColor = color,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        // ===== CHART PANEL =====

        private Panel CreateChartPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "📈 REAL-TIME CHARTS (Last 100 samples)",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Card
            };
            panel.Controls.Add(lblTitle);

            _chartPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black
            };
            _chartPanel.Paint += DrawCharts;
            panel.Controls.Add(_chartPanel);

            return panel;
        }

        private void DrawCharts(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            Rectangle rect = ((Panel)sender).ClientRectangle;
            g.Clear(Color.Black);

            // Draw grid
            using (Pen gridPen = new Pen(Color.FromArgb(40, 40, 40)))
            {
                for (int i = 0; i < rect.Height; i += 30)
                {
                    g.DrawLine(gridPen, 0, i, rect.Width, i);
                }
            }

            // Draw labels
            g.DrawString("RPM M1", new Font("Segoe UI", 9), Brushes.Cyan, 10, 10);
            g.DrawString("RPM M2", new Font("Segoe UI", 9), Brushes.LimeGreen, 10, 30);
            g.DrawString("Battery", new Font("Segoe UI", 9), Brushes.Yellow, 10, 50);

            if (_rpmM1History.Count < 2) return;

            // Draw RPM M1
            DrawLineChart(g, _rpmM1History.ToArray(), rect, Color.Cyan, 0, 300);

            // Draw RPM M2
            DrawLineChart(g, _rpmM2History.ToArray(), rect, Color.LimeGreen, 0, 300);

            // Draw Battery
            DrawLineChart(g, _batteryHistory.Select(x => (float)x).ToArray(), rect, Color.Yellow, 0, 100);
        }

        private void DrawLineChart(Graphics g, float[] data, Rectangle rect, Color color, float minValue, float maxValue)
        {
            if (data.Length < 2) return;

            int margin = 40;
            int chartWidth = rect.Width - margin * 2;
            int chartHeight = rect.Height - margin * 2;

            float xStep = (float)chartWidth / (data.Length - 1);

            using (Pen pen = new Pen(color, 2))
            {
                for (int i = 0; i < data.Length - 1; i++)
                {
                    float x1 = margin + i * xStep;
                    float y1 = margin + chartHeight - ((data[i] - minValue) / (maxValue - minValue) * chartHeight);

                    float x2 = margin + (i + 1) * xStep;
                    float y2 = margin + chartHeight - ((data[i + 1] - minValue) / (maxValue - minValue) * chartHeight);

                    // Clamp Y values
                    y1 = Math.Max(margin, Math.Min(margin + chartHeight, y1));
                    y2 = Math.Max(margin, Math.Min(margin + chartHeight, y2));

                    g.DrawLine(pen, x1, y1, x2, y2);
                }
            }
        }

        // ===== SENSOR SUMMARY PANEL (⭐ ĐÃ THÊM FRONT) =====

        private Panel CreateSensorSummaryPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "📡 SENSORS",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Card
            };
            panel.Controls.Add(lblTitle);

            var container = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 50, 10, 10),
                AutoScroll = true
            };

            int y = 10;

            // ⭐ ĐÃ THÊM "Front: ---mm"
            var lblUS = new Label
            {
                Name = "lblUS",  // ⭐ Thêm Name để có thể update sau
                Text = "🔵 Ultrasonic: OK\n   Left: ---mm\n   Front: ---mm\n   Right: ---mm",
                Location = new Point(10, y),
                Size = new Size(250, 80),  // ⭐ Tăng height từ 60 lên 80
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorScheme.TextSecondary
            };
            container.Controls.Add(lblUS);
            y += 90;  // ⭐ Tăng spacing

            var lblLDR = new Label
            {
                Name = "lblLDR",
                Text = "💡 LDR: OK\n   Left: 0\n   Right: 0",
                Location = new Point(10, y),
                Size = new Size(250, 60),
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorScheme.TextSecondary
            };
            container.Controls.Add(lblLDR);
            y += 70;

            var lblIMU = new Label
            {
                Name = "lblIMU",
                Text = "🧭 IMU: OK\n   Pitch: 0°\n   Roll: 0°\n   Heading: 0°",
                Location = new Point(10, y),
                Size = new Size(250, 80),
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorScheme.TextSecondary
            };
            container.Controls.Add(lblIMU);

            panel.Controls.Add(container);
            return panel;
        }

        // ===== EVENT LOG PANEL =====

        private Panel CreateEventLogPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "📝 EVENT LOG (Last 20 events)",
                Dock = DockStyle.Top,
                Height = 30,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Card
            };
            panel.Controls.Add(lblTitle);

            _lstEventLog = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                ForeColor = Color.White,
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None
            };
            panel.Controls.Add(_lstEventLog);

            return panel;
        }

        // ===== DATA UPDATE (⭐ ĐÃ THÊM US_FRONT) =====

        private void ReadTimer_Tick(object sender, EventArgs e)
        {
            Task.Run(() =>
            {
                try
                {
                    ushort[] irData;
                    lock (_modbusLock)
                    {
                        // ⭐ ĐỌC 34 REGISTERS (bao gồm register 33)
                        irData = _modbusManager.ReadInputRegisters(0, 34);
                    }

                    if (irData == null || irData.Length < 34) return;

                    // Parse data (⭐ ĐÃ THÊM US_FRONT)
                    float rpm1 = (short)irData[0] / 10.0f;
                    float rpm2 = (short)irData[1] / 10.0f;

                    ushort usLeft = irData[31];
                    ushort usFront = irData[33];   // ⭐ THÊM
                    ushort usRight = irData[32];

                    // Update history
                    _rpmM1History.Enqueue(Math.Abs(rpm1));
                    _rpmM2History.Enqueue(Math.Abs(rpm2));

                    if (_rpmM1History.Count > 100) _rpmM1History.Dequeue();
                    if (_rpmM2History.Count > 100) _rpmM2History.Dequeue();

                    // Update sensor data (⭐ ĐÃ THÊM US_FRONT)
                    _sensorData.RPM_M1 = rpm1;
                    _sensorData.RPM_M2 = rpm2;
                    _sensorData.US_Left = usLeft;
                    _sensorData.US_Front = usFront;  // ⭐ THÊM
                    _sensorData.US_Right = usRight;
                    _sensorData.UpdateCalculations();

                    // Battery estimation
                    int batteryPercent = _sensorData.BatteryPercent;
                    _batteryHistory.Enqueue(batteryPercent);
                    if (_batteryHistory.Count > 100) _batteryHistory.Dequeue();

                    // Update UI
                    this.Invoke((Action)(() =>
                    {
                        UpdateUI();
                    }));
                }
                catch (Exception ex)
                {
                    AddEventLog($"Read error: {ex.Message}", ColorScheme.Danger);
                }
            });
        }

        // ===== UPDATE UI (⭐ ĐÃ THÊM US_FRONT) =====

        private void UpdateUI()
        {
            // Battery
            int batteryPercent = _sensorData.BatteryPercent;
            _progBattery.Value = batteryPercent;
            _lblBatteryPercent.Text = $"{batteryPercent}%";
            _lblBatteryPercent.ForeColor = ColorScheme.GetColorByPercent(batteryPercent);
            _lblBatteryVoltage.Text = $"{_sensorData.BatteryVoltage:F1}V";

            // Speed (average RPM)
            float avgRpm = (_sensorData.RPM_M1 + _sensorData.RPM_M2) / 2.0f;
            _lblSpeed.Text = $"{Math.Abs(avgRpm):F0}\nRPM";

            // Status
            _lblWiFiStatus.Text = "📶 WiFi: Connected";
            _lblWiFiStatus.ForeColor = ColorScheme.Success;

            _lblModbusStatus.Text = "📡 Modbus: OK";
            _lblModbusStatus.ForeColor = ColorScheme.Success;

            _lblEnableStatus.Text = _sensorData.IsEnabled ? "⚡ Motor: Enabled" : "⚡ Motor: Disabled";
            _lblEnableStatus.ForeColor = _sensorData.IsEnabled ? ColorScheme.Success : ColorScheme.TextMuted;

            // ⭐ UPDATE SENSOR SUMMARY (ĐÃ THÊM FRONT)
            var lblUS = this.Controls.Find("lblUS", true).FirstOrDefault() as Label;
            if (lblUS != null)
            {
                string leftStr = (_sensorData.US_Left == 0) ? "TIMEOUT" : $"{_sensorData.US_Left}mm";
                string frontStr = (_sensorData.US_Front == 0) ? "TIMEOUT" : $"{_sensorData.US_Front}mm";  // ⭐ THÊM
                string rightStr = (_sensorData.US_Right == 0) ? "TIMEOUT" : $"{_sensorData.US_Right}mm";

                lblUS.Text = $"🔵 Ultrasonic: OK\n   Left: {leftStr}\n   Front: {frontStr}\n   Right: {rightStr}";
            }

            // Check for warnings
            if (_sensorData.HasDangerousObstacle())
            {
                AddEventLog($"⚠️ DANGER! Obstacle detected nearby", ColorScheme.Danger);
            }
        }

        private void AddEventLog(string message, Color color)
        {
            if (_lstEventLog.InvokeRequired)
            {
                _lstEventLog.Invoke((Action)(() => AddEventLog(message, color)));
                return;
            }

            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            _lstEventLog.Items.Insert(0, $"[{timestamp}] {message}");

            // Keep only last 20
            while (_lstEventLog.Items.Count > 20)
            {
                _lstEventLog.Items.RemoveAt(_lstEventLog.Items.Count - 1);
            }
        }

        private void FrmDashboard_FormClosing(object sender, FormClosingEventArgs e)
        {
            _readTimer?.Stop();
            _readTimer?.Dispose();
            _chartTimer?.Stop();
            _chartTimer?.Dispose();
        }
    }
}