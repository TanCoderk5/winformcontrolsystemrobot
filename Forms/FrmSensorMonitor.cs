using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using RobotControlSystem.Core;
using RobotControlSystem.Utils;

namespace RobotControlSystem.Forms
{
    public partial class FrmSensorMonitor : Form
    {
        private ModbusManager _modbusManager;
        private SensorData _sensorData;
        private Logger _logger;

        // UI Components
        private DataGridView _dgvMotors;
        private Panel _chartPanel;
        private GroupBox _grpUltrasonic;
        private GroupBox _grpLDR;
        private GroupBox _grpIMU;
        private GroupBox _grpSystem;

        // Data history for charts
        private Queue<SensorData> _dataHistory = new Queue<SensorData>(300); // 5 mins at 100ms

        // Timers
        private System.Windows.Forms.Timer _readTimer;
        private System.Windows.Forms.Timer _chartTimer;

        // Lock
        private readonly object _modbusLock = new object();

        public FrmSensorMonitor(ModbusManager modbusManager, SensorData sensorData, Logger logger)
        {
            InitializeComponent();

            _modbusManager = modbusManager;
            _sensorData = sensorData;
            _logger = logger;
        }

        private void FrmSensorMonitor_Load(object sender, EventArgs e)
        {
            this.BackColor = ColorScheme.Background;
            this.Dock = DockStyle.Fill;

            CreateUI();
            InitializeDataGrid();

            // Start timers
            _readTimer = new System.Windows.Forms.Timer();
            _readTimer.Interval = 100; // 100ms
            _readTimer.Tick += ReadTimer_Tick;
            _readTimer.Start();

            _chartTimer = new System.Windows.Forms.Timer();
            _chartTimer.Interval = 50; // 50ms for smooth animation
            _chartTimer.Tick += (s, ev) => _chartPanel?.Invalidate();
            _chartTimer.Start();

            _logger.Info("Sensor Monitor initialized");
        }

        private void CreateUI()
        {
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3,
                Padding = new Padding(10),
                BackColor = ColorScheme.Background
            };

            // Column styles: 60% | 40%
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

            // Row styles: 40% | 40% | 20%
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));

            // Row 0
            mainLayout.Controls.Add(CreateChartPanel(), 0, 0);
            mainLayout.Controls.Add(CreateUltrasonicPanel(), 1, 0);

            // Row 1
            mainLayout.Controls.Add(CreateMotorDataGrid(), 0, 1);
            mainLayout.Controls.Add(CreateLDRPanel(), 1, 1);

            // Row 2
            var bottomLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };
            bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            bottomLayout.Controls.Add(CreateIMUPanel(), 0, 0);
            bottomLayout.Controls.Add(CreateSystemPanel(), 1, 0);

            mainLayout.SetColumnSpan(bottomLayout, 2);
            mainLayout.Controls.Add(bottomLayout, 0, 2);

            this.Controls.Add(mainLayout);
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
                Text = "📈 REAL-TIME CHARTS (5 minutes history)",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Primary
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

            if (_dataHistory.Count < 2) return;

            // Draw grid
            using (Pen gridPen = new Pen(Color.FromArgb(30, 30, 30)))
            {
                for (int i = 0; i < rect.Height; i += 40)
                    g.DrawLine(gridPen, 0, i, rect.Width, i);
                for (int i = 0; i < rect.Width; i += 50)
                    g.DrawLine(gridPen, i, 0, i, rect.Height);
            }

            // Legend
            int legendY = 10;
            g.FillRectangle(new SolidBrush(ColorScheme.Chart.RPM_M1), 10, legendY, 15, 15);
            g.DrawString("RPM M1", new Font("Segoe UI", 9), Brushes.White, 30, legendY);

            g.FillRectangle(new SolidBrush(ColorScheme.Chart.RPM_M2), 120, legendY, 15, 15);
            g.DrawString("RPM M2", new Font("Segoe UI", 9), Brushes.White, 140, legendY);

            g.FillRectangle(new SolidBrush(ColorScheme.Chart.Battery), 230, legendY, 15, 15);
            g.DrawString("Battery", new Font("Segoe UI", 9), Brushes.White, 250, legendY);

            var data = _dataHistory.ToArray();

            // Draw RPM M1
            DrawLineChart(g, data.Select(d => Math.Abs(d.RPM_M1)).ToArray(), rect,
                          ColorScheme.Chart.RPM_M1, 0, 300);

            // Draw RPM M2
            DrawLineChart(g, data.Select(d => Math.Abs(d.RPM_M2)).ToArray(), rect,
                          ColorScheme.Chart.RPM_M2, 0, 300);

            // Draw Battery
            DrawLineChart(g, data.Select(d => (float)d.BatteryPercent).ToArray(), rect,
                          ColorScheme.Chart.Battery, 0, 100);
        }

        private void DrawLineChart(Graphics g, float[] data, Rectangle rect, Color color, float minValue, float maxValue)
        {
            if (data.Length < 2) return;

            int margin = 40;
            int chartWidth = rect.Width - margin * 2;
            int chartHeight = rect.Height - margin * 2 - 30; // -30 for legend

            float xStep = (float)chartWidth / (data.Length - 1);

            using (Pen pen = new Pen(color, 2))
            {
                for (int i = 0; i < data.Length - 1; i++)
                {
                    float x1 = margin + i * xStep;
                    float y1 = margin + 30 + chartHeight - ((data[i] - minValue) / (maxValue - minValue) * chartHeight);

                    float x2 = margin + (i + 1) * xStep;
                    float y2 = margin + 30 + chartHeight - ((data[i + 1] - minValue) / (maxValue - minValue) * chartHeight);

                    y1 = Math.Max(margin + 30, Math.Min(margin + 30 + chartHeight, y1));
                    y2 = Math.Max(margin + 30, Math.Min(margin + 30 + chartHeight, y2));

                    g.DrawLine(pen, x1, y1, x2, y2);
                }
            }
        }

        // ===== MOTOR DATA GRID =====

        private Panel CreateMotorDataGrid()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "⚙️ MOTOR & ENCODER DETAILS",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Danger
            };
            panel.Controls.Add(lblTitle);

            _dgvMotors = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = ColorScheme.Card,
                ForeColor = ColorScheme.TextPrimary,
                Font = new Font("Segoe UI", 10),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };

            panel.Controls.Add(_dgvMotors);

            return panel;
        }

        private void InitializeDataGrid()
        {
            _dgvMotors.Columns.Add("Motor", "Motor");
            _dgvMotors.Columns.Add("RPM", "RPM");
            _dgvMotors.Columns.Add("Encoder", "Encoder");
            _dgvMotors.Columns.Add("Distance", "Distance (m)");
            _dgvMotors.Columns.Add("Status", "Status");

            _dgvMotors.Rows.Add("M1", "0.0", "-", "-", "OK");
            _dgvMotors.Rows.Add("M2", "0.0", "-", "-", "OK");
            _dgvMotors.Rows.Add("M3", "0.0", "-", "-", "N/A");
            _dgvMotors.Rows.Add("M4", "0.0", "-", "-", "N/A");
        }

        // ===== ULTRASONIC PANEL (ĐÃ THÊM FRONT) =====

        private Panel CreateUltrasonicPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            _grpUltrasonic = new GroupBox
            {
                Text = "📏 ULTRASONIC SENSORS",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                Padding = new Padding(10)
            };

            int y = 30;

            // ⭐ THÊM "🔵 Front:"
            CreateSensorDisplay(_grpUltrasonic, "🔵 Front:", "lbl_US_Front", "0 mm", y);
            y += 50;

            CreateSensorDisplay(_grpUltrasonic, "🔵 Left:", "lbl_US_Left", "0 mm", y);
            y += 50;

            CreateSensorDisplay(_grpUltrasonic, "🔵 Right:", "lbl_US_Right", "0 mm", y);
            y += 70;

            var lblStatus = new Label
            {
                Name = "lbl_US_Status",
                Text = "Status: OK",
                Location = new Point(20, y),
                Size = new Size(300, 30),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.Success
            };
            _grpUltrasonic.Controls.Add(lblStatus);

            panel.Controls.Add(_grpUltrasonic);
            return panel;
        }

        // ===== LDR PANEL =====

        private Panel CreateLDRPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            _grpLDR = new GroupBox
            {
                Text = "💡 LIGHT SENSORS (LDR)",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                Padding = new Padding(10)
            };

            int y = 30;

            CreateSensorDisplay(_grpLDR, "💡 Left:", "lbl_LDR_Left", "0", y);
            y += 50;

            CreateSensorDisplay(_grpLDR, "💡 Right:", "lbl_LDR_Right", "0", y);
            y += 50;

            CreateSensorDisplay(_grpLDR, "📊 Diff:", "lbl_LDR_Diff", "0", y);
            y += 50;

            var lblLine = new Label
            {
                Name = "lbl_Line_Status",
                Text = "Line: CENTER",
                Location = new Point(20, y),
                Size = new Size(300, 30),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.Success
            };
            _grpLDR.Controls.Add(lblLine);

            panel.Controls.Add(_grpLDR);
            return panel;
        }

        // ===== IMU PANEL =====

        private Panel CreateIMUPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            _grpIMU = new GroupBox
            {
                Text = "🧭 IMU (Accelerometer & Magnetometer)",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                Padding = new Padding(10)
            };

            int y = 30;

            CreateSensorDisplay(_grpIMU, "ACC X:", "lbl_ACC_X", "0", y);
            CreateSensorDisplay(_grpIMU, "ACC Y:", "lbl_ACC_Y", "0", y, 200);
            y += 40;

            CreateSensorDisplay(_grpIMU, "ACC Z:", "lbl_ACC_Z", "0", y);
            CreateSensorDisplay(_grpIMU, "Pitch:", "lbl_Pitch", "0°", y, 200);
            y += 40;

            CreateSensorDisplay(_grpIMU, "MAG X:", "lbl_MAG_X", "0", y);
            CreateSensorDisplay(_grpIMU, "MAG Y:", "lbl_MAG_Y", "0", y, 200);
            y += 40;

            CreateSensorDisplay(_grpIMU, "MAG Z:", "lbl_MAG_Z", "0", y);
            CreateSensorDisplay(_grpIMU, "Roll:", "lbl_Roll", "0°", y, 200);
            y += 40;

            var lblHeading = new Label
            {
                Name = "lbl_Heading_Full",
                Text = "Heading: 0° (N)",
                Location = new Point(20, y),
                Size = new Size(350, 30),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextAccent
            };
            _grpIMU.Controls.Add(lblHeading);

            panel.Controls.Add(_grpIMU);
            return panel;
        }

        // ===== SYSTEM PANEL =====

        private Panel CreateSystemPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            _grpSystem = new GroupBox
            {
                Text = "🔧 SYSTEM & ACTIONS",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                Padding = new Padding(10)
            };

            int y = 30;

            var btnExportCSV = new Button
            {
                Text = "📥 EXPORT TO CSV",
                Location = new Point(20, y),
                Size = new Size(200, 40),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Success,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnExportCSV.FlatAppearance.BorderSize = 0;
            btnExportCSV.Click += BtnExportCSV_Click;
            _grpSystem.Controls.Add(btnExportCSV);
            y += 50;

            var btnResetStats = new Button
            {
                Text = "🔄 RESET STATISTICS",
                Location = new Point(20, y),
                Size = new Size(200, 40),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Warning,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnResetStats.FlatAppearance.BorderSize = 0;
            btnResetStats.Click += BtnResetStats_Click;
            _grpSystem.Controls.Add(btnResetStats);
            y += 50;

            var lblDataPoints = new Label
            {
                Name = "lbl_DataPoints",
                Text = $"Data Points: 0 / 300",
                Location = new Point(20, y),
                Size = new Size(300, 25),
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorScheme.TextSecondary
            };
            _grpSystem.Controls.Add(lblDataPoints);

            panel.Controls.Add(_grpSystem);
            return panel;
        }

        private void CreateSensorDisplay(GroupBox parent, string label, string name, string defaultValue, int y, int offsetX = 0)
        {
            var lblName = new Label
            {
                Text = label,
                Location = new Point(20 + offsetX, y),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = ColorScheme.TextSecondary
            };
            parent.Controls.Add(lblName);

            var lblValue = new Label
            {
                Name = name,
                Text = defaultValue,
                Location = new Point(120 + offsetX, y),
                Size = new Size(80, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextAccent,
                TextAlign = ContentAlignment.MiddleRight
            };
            parent.Controls.Add(lblValue);
        }

        // ===== DATA UPDATE =====

        private void ReadTimer_Tick(object sender, EventArgs e)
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

                    // Parse all sensor data (ĐÃ THÊM US_FRONT)
                    var snapshot = new SensorData
                    {
                        RPM_M1 = (short)irData[0] / 10.0f,
                        RPM_M2 = (short)irData[1] / 10.0f,
                        Encoder1 = ((long)irData[5] << 16) | irData[4],
                        Encoder2 = ((long)irData[7] << 16) | irData[6],
                        LDR_Left = irData[10],
                        LDR_Right = irData[11],
                        ACC_X = (short)irData[20],
                        ACC_Y = (short)irData[21],
                        ACC_Z = (short)irData[22],
                        MAG_X = (short)irData[23],
                        MAG_Y = (short)irData[24],
                        MAG_Z = (short)irData[25],
                        US_Front = irData[33],  // ⭐ THÊM US_Front
                        US_Left = irData[31],
                        US_Right = irData[32]
                    };

                    snapshot.LDR_Diff = snapshot.LDR_Left - snapshot.LDR_Right;
                    snapshot.UpdateCalculations();

                    // Add to history
                    _dataHistory.Enqueue(snapshot);
                    if (_dataHistory.Count > 300) _dataHistory.Dequeue();

                    // Update UI
                    this.Invoke((Action)(() => UpdateUI(snapshot)));
                }
                catch (Exception ex)
                {
                    _logger.Error($"Read error: {ex.Message}");
                }
            });
        }

        private void UpdateUI(SensorData data)
        {
            // Update Ultrasonic (ĐÃ THÊM US_FRONT)
            UpdateLabel("lbl_US_Front", $"{data.US_Front} mm");  // ⭐ THÊM
            UpdateLabel("lbl_US_Left", $"{data.US_Left} mm");
            UpdateLabel("lbl_US_Right", $"{data.US_Right} mm");

            var usStatus = _grpUltrasonic.Controls["lbl_US_Status"] as Label;
            if (data.HasDangerousObstacle())
            {
                usStatus.Text = "Status: ⚠️ DANGER!";
                usStatus.ForeColor = ColorScheme.Danger;
            }
            else if (data.HasWarningObstacle())
            {
                usStatus.Text = "Status: ⚠️ Warning";
                usStatus.ForeColor = ColorScheme.Warning;
            }
            else
            {
                usStatus.Text = "Status: ✓ OK";
                usStatus.ForeColor = ColorScheme.Success;
            }

            // Update LDR
            UpdateLabel("lbl_LDR_Left", $"{data.LDR_Left}");
            UpdateLabel("lbl_LDR_Right", $"{data.LDR_Right}");
            UpdateLabel("lbl_LDR_Diff", $"{data.LDR_Diff}");

            var lineStatus = _grpLDR.Controls["lbl_Line_Status"] as Label;
            if (Math.Abs(data.LDR_Diff) < 1000)
                lineStatus.Text = "Line: CENTER";
            else if (data.LDR_Diff > 0)
                lineStatus.Text = "Line: LEFT";
            else
                lineStatus.Text = "Line: RIGHT";

            // Update IMU
            UpdateLabel("lbl_ACC_X", $"{data.ACC_X}");
            UpdateLabel("lbl_ACC_Y", $"{data.ACC_Y}");
            UpdateLabel("lbl_ACC_Z", $"{data.ACC_Z}");
            UpdateLabel("lbl_MAG_X", $"{data.MAG_X}");
            UpdateLabel("lbl_MAG_Y", $"{data.MAG_Y}");
            UpdateLabel("lbl_MAG_Z", $"{data.MAG_Z}");
            UpdateLabel("lbl_Pitch", $"{data.Pitch:F1}°");
            UpdateLabel("lbl_Roll", $"{data.Roll:F1}°");

            var headingFull = _grpIMU.Controls["lbl_Heading_Full"] as Label;
            headingFull.Text = $"Heading: {data.Heading:F0}° ({data.GetCompassDirection()})";

            // Update Motor DataGrid
            _dgvMotors.Rows[0].Cells[1].Value = $"{data.RPM_M1:F1}";
            _dgvMotors.Rows[0].Cells[2].Value = $"{data.Encoder1}";
            _dgvMotors.Rows[0].Cells[3].Value = $"{data.DistanceM2:F2}";

            _dgvMotors.Rows[1].Cells[1].Value = $"{data.RPM_M2:F1}";
            _dgvMotors.Rows[1].Cells[2].Value = $"{data.Encoder2}";
            _dgvMotors.Rows[1].Cells[3].Value = $"{data.DistanceM2:F2}";

            // Update data points count
            UpdateLabel("lbl_DataPoints", $"Data Points: {_dataHistory.Count} / 300");
        }

        private void UpdateLabel(string name, string value)
        {
            var controls = this.Controls.Find(name, true);
            if (controls.Length > 0 && controls[0] is Label label)
                label.Text = value;
        }

        // ===== BUTTON HANDLERS =====

        private void BtnExportCSV_Click(object sender, EventArgs e)
        {
            try
            {
                var sfd = new SaveFileDialog
                {
                    Filter = "CSV Files (*.csv)|*.csv",
                    FileName = $"sensor_data_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                };

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine(SensorData.CSVHeader());

                    foreach (var data in _dataHistory)
                    {
                        sb.AppendLine(data.ToCSV());
                    }

                    File.WriteAllText(sfd.FileName, sb.ToString());

                    _logger.Success($"Data exported to: {sfd.FileName}");
                    MessageBox.Show($"Exported {_dataHistory.Count} data points to CSV!",
                                    "Export Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Export failed: {ex.Message}");
                MessageBox.Show($"Export failed: {ex.Message}", "Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnResetStats_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show("Clear all data history?", "Confirm Reset",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                _dataHistory.Clear();
                _logger.Info("Statistics reset");
            }
        }

        private void FrmSensorMonitor_FormClosing(object sender, FormClosingEventArgs e)
        {
            _readTimer?.Stop();
            _readTimer?.Dispose();
            _chartTimer?.Stop();
            _chartTimer?.Dispose();
        }
    }
}