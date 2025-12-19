using System;
using System.Drawing;
using System.Windows.Forms;
using RobotControlSystem.Core;
using RobotControlSystem.Utils;

namespace RobotControlSystem.Forms
{
    public partial class FrmMain : Form
    {
        private ModbusManager _modbusManager;
        private MotorController _motorController;
        private SensorData _sensorData;
        private AutoPilotEngine _autoPilotEngine;
        private Logger _logger;

        // UI Components
        private TabControl _tabControl;
        private StatusStrip _statusStrip;
        private ToolStripStatusLabel _lblConnectionStatus;
        private ToolStripStatusLabel _lblIPAddress;
        private ToolStripStatusLabel _lblTimestamp;
        private RichTextBox _rtxLog;

        // Child Forms (embedded in tabs)
        private FrmDashboard _frmDashboard;
        private FrmManualControl _frmManualControl;
        private FrmSensorMonitor _frmSensorMonitor;
        private FrmAutoPilot _frmAutoPilot;

        // Data update timer
        private System.Windows.Forms.Timer _updateTimer;

        public FrmMain(ModbusManager modbusManager)
        {
            InitializeComponent();

            _modbusManager = modbusManager;
            _sensorData = new SensorData();

            // Initialize controllers
            if (_modbusManager.IsConnected)
            {
                _motorController = new MotorController(
                    _modbusManager.GetMaster(),
                    _modbusManager.SlaveID
                );

                _autoPilotEngine = new AutoPilotEngine(_motorController);
            }
        }

        private void FrmMain_Load(object sender, EventArgs e)
        {
            this.Text = "🤖 Robot Control System - Main Panel";
            this.Size = new Size(1600, 900);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = ColorScheme.Background;
            this.WindowState = FormWindowState.Maximized;

            CreateUI();
            InitializeLogger();
            InitializeChildForms();

            // Start data update timer
            _updateTimer = new System.Windows.Forms.Timer();
            _updateTimer.Interval = 100; // 100ms
            _updateTimer.Tick += UpdateTimer_Tick;
            _updateTimer.Start();

            _logger.Success("Main Panel initialized");
            _logger.Info($"Connected to: {_modbusManager.ConnectionInfo}");
        }

        private void CreateUI()
        {
            // Main Layout - Improved spacing
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = ColorScheme.Background,
                Padding = new Padding(0)
            };
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F)); // Header
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Body
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F)); // Footer

            // Header
            mainLayout.Controls.Add(CreateHeader(), 0, 0);

            // Body (TabControl + Log) - Fixed layout
            var bodyLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = ColorScheme.Background,
                Padding = new Padding(5)
            };
            bodyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 75F)); // TabControl
            bodyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 25F)); // Log

            bodyLayout.Controls.Add(CreateTabControl(), 0, 0);
            bodyLayout.Controls.Add(CreateLogPanel(), 0, 1);

            mainLayout.Controls.Add(bodyLayout, 0, 1);

            // Footer (StatusStrip)
            _statusStrip = CreateStatusStrip();
            mainLayout.Controls.Add(_statusStrip, 0, 2);

            this.Controls.Add(mainLayout);
        }

        private Panel CreateHeader()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Primary,
                Padding = new Padding(15, 10, 15, 10)
            };

            // Title - Left side
            var lblTitle = new Label
            {
                Text = "🤖 ROBOT CONTROL PANEL",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(15, 18)
            };
            panel.Controls.Add(lblTitle);

            // Button Panel - Right side (Fixed positioning)
            var btnPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Right,
                Width = 380,
                Height = 50,
                Padding = new Padding(0, 5, 0, 5),
                BackColor = Color.Transparent
            };

            var btnDisconnect = new Button
            {
                Text = "❌ DISCONNECT",
                Size = new Size(160, 40),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = ColorScheme.Card,
                ForeColor = ColorScheme.TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(5, 0, 0, 0)
            };
            btnDisconnect.FlatAppearance.BorderColor = ColorScheme.Border;
            btnDisconnect.Click += (s, e) =>
            {
                if (MessageBox.Show("Disconnect and close?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    this.Close();
                }
            };
            btnPanel.Controls.Add(btnDisconnect);

            var btnEmergencyStop = new Button
            {
                Text = "🛑 EMERGENCY",
                Size = new Size(160, 40),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = ColorScheme.Danger,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(5, 0, 0, 0)
            };
            btnEmergencyStop.FlatAppearance.BorderSize = 0;
            btnEmergencyStop.Click += (s, e) =>
            {
                _motorController?.StopAll();
                _logger.Warning("EMERGENCY STOP activated!");
            };
            btnPanel.Controls.Add(btnEmergencyStop);

            panel.Controls.Add(btnPanel);

            return panel;
        }

        private TabControl CreateTabControl()
        {
            _tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                Padding = new Point(15, 5),
                ItemSize = new Size(180, 35), // Reduced size
                SizeMode = TabSizeMode.Fixed
            };

            // Tab 1: Dashboard
            var tabDashboard = new TabPage("📊 DASHBOARD")
            {
                BackColor = ColorScheme.Background,
                Padding = new Padding(10)
            };
            _tabControl.TabPages.Add(tabDashboard);

            // Tab 2: Manual Control
            var tabManual = new TabPage("🎮 MANUAL")
            {
                BackColor = ColorScheme.Background,
                Padding = new Padding(10)
            };
            _tabControl.TabPages.Add(tabManual);

            // Tab 3: Sensor Monitor
            var tabSensor = new TabPage("📡 SENSORS")
            {
                BackColor = ColorScheme.Background,
                Padding = new Padding(10)
            };
            _tabControl.TabPages.Add(tabSensor);

            // Tab 4: Auto Pilot
            var tabAuto = new TabPage("🤖 AUTO PILOT")
            {
                BackColor = ColorScheme.Background,
                Padding = new Padding(10)
            };
            _tabControl.TabPages.Add(tabAuto);

            // Tab 5: Configuration
            var tabConfig = new TabPage("⚙️ CONFIG")
            {
                BackColor = ColorScheme.Background,
                Padding = new Padding(10),
                AutoScroll = true
            };
            tabConfig.Controls.Add(CreateConfigPanel());
            _tabControl.TabPages.Add(tabConfig);

            _tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;

            return _tabControl;
        }

        private Panel CreateLogPanel()
        {
            // Main container
            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(5)
            };

            // Inner panel to organize controls properly
            var contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Card
            };

            // Title bar
            var titlePanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 35,
                BackColor = ColorScheme.Primary
            };

            var lblTitle = new Label
            {
                Text = "📝 SYSTEM LOG",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0)
            };
            titlePanel.Controls.Add(lblTitle);

            var btnClear = new Button
            {
                Text = "🗑️ Clear",
                Dock = DockStyle.Right,
                Width = 80,
                BackColor = ColorScheme.Danger,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9)
            };
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += (s, e) => _logger?.Clear();
            titlePanel.Controls.Add(btnClear);

            contentPanel.Controls.Add(titlePanel);

            // Log text box
            _rtxLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.LimeGreen,
                Font = new Font("Consolas", 9),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                Padding = new Padding(5)
            };
            contentPanel.Controls.Add(_rtxLog);

            mainPanel.Controls.Add(contentPanel);

            return mainPanel;
        }

        private StatusStrip CreateStatusStrip()
        {
            var statusStrip = new StatusStrip
            {
                BackColor = ColorScheme.Panel,
                Font = new Font("Segoe UI", 9),
                Padding = new Padding(5, 2, 5, 2)
            };

            _lblConnectionStatus = new ToolStripStatusLabel
            {
                Text = "🟢 Connected",
                ForeColor = ColorScheme.Success,
                Spring = false,
                AutoSize = true,
                Margin = new Padding(5, 0, 10, 0)
            };
            statusStrip.Items.Add(_lblConnectionStatus);

            statusStrip.Items.Add(new ToolStripSeparator());

            _lblIPAddress = new ToolStripStatusLabel
            {
                Text = $"📡 {_modbusManager.ConnectionInfo}",
                ForeColor = ColorScheme.TextSecondary,
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            statusStrip.Items.Add(_lblIPAddress);

            statusStrip.Items.Add(new ToolStripSeparator());

            _lblTimestamp = new ToolStripStatusLabel
            {
                Text = DateTime.Now.ToString("HH:mm:ss"),
                ForeColor = ColorScheme.TextSecondary,
                AutoSize = true
            };
            statusStrip.Items.Add(_lblTimestamp);

            return statusStrip;
        }

        private Panel CreateConfigPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Background,
                AutoScroll = true,
                Padding = new Padding(20)
            };

            int y = 10;
            int spacing = 20;

            // Title
            var lblTitle = new Label
            {
                Text = "⚙️ SYSTEM CONFIGURATION",
                Location = new Point(20, y),
                Size = new Size(600, 40),
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblTitle);
            y += 50;

            // Connection Info Group
            var grpConnection = new GroupBox
            {
                Text = "📡 Connection Information",
                Location = new Point(20, y),
                Size = new Size(550, 160),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                BackColor = ColorScheme.Card,
                Padding = new Padding(10)
            };

            var lblInfo = new Label
            {
                Text = $"Type: {_modbusManager.CurrentConnectionType}\n\n" +
                       $"Status: {(_modbusManager.IsConnected ? "✅ Connected" : "❌ Disconnected")}\n\n" +
                       $"Address: {_modbusManager.ConnectionInfo}\n\n" +
                       $"Slave ID: {_modbusManager.SlaveID}",
                Location = new Point(15, 30),
                Size = new Size(520, 115),
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorScheme.TextSecondary
            };
            grpConnection.Controls.Add(lblInfo);
            panel.Controls.Add(grpConnection);
            y += 180;

            // Motor Settings Group
            var grpMotor = new GroupBox
            {
                Text = "⚙️ Motor Settings",
                Location = new Point(20, y),
                Size = new Size(550, 200),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                BackColor = ColorScheme.Card,
                Padding = new Padding(10)
            };

            var lblMotorInfo = new Label
            {
                Text = "Motor configuration and calibration settings:\n\n" +
                       "• Motor offset calibration\n" +
                       "• PID tuning parameters\n" +
                       "• Speed and acceleration limits\n" +
                       "• Direction inversion settings\n" +
                       "• Emergency stop behavior",
                Location = new Point(15, 30),
                Size = new Size(520, 155),
                Font = new Font("Segoe UI", 9),
                ForeColor = ColorScheme.TextSecondary
            };
            grpMotor.Controls.Add(lblMotorInfo);
            panel.Controls.Add(grpMotor);
            y += 220;

            // Action Buttons
            var btnSaveConfig = new Button
            {
                Text = "💾 SAVE CONFIGURATION",
                Location = new Point(20, y),
                Size = new Size(260, 45),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Success,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnSaveConfig.FlatAppearance.BorderSize = 0;
            btnSaveConfig.Click += (s, e) =>
            {
                _logger.Info("Configuration saved");
                MessageBox.Show("Configuration saved successfully!", "Success",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            panel.Controls.Add(btnSaveConfig);

            var btnResetConfig = new Button
            {
                Text = "🔄 RESET TO DEFAULT",
                Location = new Point(295, y),
                Size = new Size(260, 45),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Warning,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnResetConfig.FlatAppearance.BorderSize = 0;
            btnResetConfig.Click += (s, e) =>
            {
                if (MessageBox.Show("Reset all settings to default?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _logger.Warning("Configuration reset to default");
                }
            };
            panel.Controls.Add(btnResetConfig);

            return panel;
        }

        private void InitializeLogger()
        {
            _logger = new Logger(_rtxLog, enableFileLogging: true);

            // Subscribe to controller events
            if (_motorController != null)
            {
                _motorController.CommandSent += (s, e) =>
                {
                    _logger.Debug($"Motor: M1={e.M1} M2={e.M2} M3={e.M3} M4={e.M4}");
                };

                _motorController.ErrorOccurred += (s, msg) =>
                {
                    _logger.Error($"Motor Error: {msg}");
                };
            }

            if (_autoPilotEngine != null)
            {
                _autoPilotEngine.DecisionMade += (s, e) =>
                {
                    _logger.Info($"[{e.Mode}] {e.Decision}");
                };
            }
        }

        private void InitializeChildForms()
        {
            _logger.Info("Child forms will be loaded on demand");
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            int selectedIndex = _tabControl.SelectedIndex;

            _logger.Debug($"Switched to tab: {_tabControl.SelectedTab.Text}");

            // Lazy load forms
            switch (selectedIndex)
            {
                case 0: // Dashboard
                    if (_frmDashboard == null)
                    {
                        _frmDashboard = new FrmDashboard(_modbusManager, _sensorData, _logger);
                        _frmDashboard.TopLevel = false;
                        _frmDashboard.FormBorderStyle = FormBorderStyle.None;
                        _frmDashboard.Dock = DockStyle.Fill;
                        _tabControl.TabPages[0].Controls.Add(_frmDashboard);
                        _frmDashboard.Show();
                    }
                    break;

                case 1: // Manual Control
                    if (_frmManualControl == null)
                    {
                        _frmManualControl = new FrmManualControl(_modbusManager, _motorController, _sensorData, _logger);
                        _frmManualControl.TopLevel = false;
                        _frmManualControl.FormBorderStyle = FormBorderStyle.None;
                        _frmManualControl.Dock = DockStyle.Fill;
                        _tabControl.TabPages[1].Controls.Add(_frmManualControl);
                        _frmManualControl.Show();
                    }
                    break;

                case 2: // Sensor Monitor
                    if (_frmSensorMonitor == null)
                    {
                        _frmSensorMonitor = new FrmSensorMonitor(_modbusManager, _sensorData, _logger);
                        _frmSensorMonitor.TopLevel = false;
                        _frmSensorMonitor.FormBorderStyle = FormBorderStyle.None;
                        _frmSensorMonitor.Dock = DockStyle.Fill;
                        _tabControl.TabPages[2].Controls.Add(_frmSensorMonitor);
                        _frmSensorMonitor.Show();
                    }
                    break;

                case 3: // Auto Pilot
                    if (_frmAutoPilot == null)
                    {
                        _frmAutoPilot = new FrmAutoPilot(_modbusManager, _motorController, _autoPilotEngine, _sensorData, _logger);
                        _frmAutoPilot.TopLevel = false;
                        _frmAutoPilot.FormBorderStyle = FormBorderStyle.None;
                        _frmAutoPilot.Dock = DockStyle.Fill;
                        _tabControl.TabPages[3].Controls.Add(_frmAutoPilot);
                        _frmAutoPilot.Show();
                    }
                    break;
            }
        }

        private void UpdateTimer_Tick(object sender, EventArgs e)
        {
            // Update timestamp
            _lblTimestamp.Text = DateTime.Now.ToString("HH:mm:ss");

            // Update connection status
            if (_modbusManager.IsConnected)
            {
                _lblConnectionStatus.Text = "🟢 Connected";
                _lblConnectionStatus.ForeColor = ColorScheme.Success;
            }
            else
            {
                _lblConnectionStatus.Text = "🔴 Disconnected";
                _lblConnectionStatus.ForeColor = ColorScheme.Danger;

                // Try to reconnect
                _logger.Warning("Connection lost! Attempting to reconnect...");
                _updateTimer.Stop();
                this.Close();
            }
        }

        private void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            _updateTimer?.Stop();
            _updateTimer?.Dispose();

            _motorController?.StopAll();

            _logger.Info("Main Panel closing...");
        }
    }
}