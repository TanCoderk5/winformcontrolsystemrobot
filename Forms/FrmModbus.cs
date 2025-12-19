using System;
using System.Drawing;
using System.IO.Ports;
using System.Windows.Forms;
using RobotControlSystem.Core;
using RobotControlSystem.Utils;

namespace RobotControlSystem.Forms
{
    public partial class FrmModbus : Form
    {
        private ModbusManager _modbusManager;
        private Logger _logger;

        // UI Components
        private TabControl _tabControl;
        private RichTextBox _rtxLog;

        // TCP Controls
        private TextBox _txtIP;
        private TextBox _txtPort;
        private TextBox _txtSlaveID;
        private Button _btnConnectTCP;
        private Button _btnTestConnection;

        // RTU Controls
        private ComboBox _cboPortName;
        private ComboBox _cboBaudRate;
        private Button _btnRefreshPorts;
        private Button _btnConnectRTU;

        // Action Buttons
        private Button _btnOpenControlPanel;
        private Button _btnClearLog;
        private Button _btnDisconnect;

        // Status
        private Label _lblStatus;
        private Label _lblConnectionInfo;

        public FrmModbus()
        {
            InitializeComponent();

            _modbusManager = new ModbusManager();

            // Subscribe to events
            _modbusManager.Connected += OnConnected;
            _modbusManager.Disconnected += OnDisconnected;
            _modbusManager.LogMessage += OnLogMessage;
            _modbusManager.ErrorOccurred += OnError;
        }

        private void FrmModbus_Load(object sender, EventArgs e)
        {
            this.Text = "🔌 Robot Control System - Modbus Connection";
            this.Size = new Size(900, 700);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = ColorScheme.Background;

            // IMPORTANT: CreateUI() FIRST to initialize all controls
            CreateUI();

            // THEN call methods that use those controls
            _logger = new Logger(_rtxLog, enableFileLogging: true);
            _logger.Info("Application started");
            _logger.Info($"Log file: {_logger.GetLogFilePath()}");

            LoadDefaultSettings();
            RefreshSerialPorts();
        }

        private void CreateUI()
        {
            // Main Layout
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10),
                BackColor = ColorScheme.Background
            };
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));

            // Header
            mainLayout.Controls.Add(CreateHeader(), 0, 0);

            // Body (TabControl + Log)
            var bodyLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = ColorScheme.Background
            };
            bodyLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            bodyLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            bodyLayout.Controls.Add(CreateConnectionPanel(), 0, 0);
            bodyLayout.Controls.Add(CreateLogPanel(), 1, 0);

            mainLayout.Controls.Add(bodyLayout, 0, 1);

            // Footer
            mainLayout.Controls.Add(CreateFooter(), 0, 2);

            this.Controls.Add(mainLayout);
        }

        private Panel CreateHeader()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Primary,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "🤖 ROBOT CONTROL SYSTEM",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = Color.White,
                Dock = DockStyle.Top,
                Height = 40,
                TextAlign = ContentAlignment.MiddleCenter
            };
            panel.Controls.Add(lblTitle);

            _lblStatus = new Label
            {
                Text = "⚫ DISCONNECTED",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = Color.Orange,
                Dock = DockStyle.Bottom,
                Height = 30,
                TextAlign = ContentAlignment.MiddleCenter
            };
            panel.Controls.Add(_lblStatus);

            return panel;
        }

        private Panel CreateConnectionPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            _tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10)
            };

            // Tab TCP
            var tabTCP = new TabPage("📡 TCP / IP");
            tabTCP.BackColor = ColorScheme.Card;
            tabTCP.Controls.Add(CreateTCPPanel());
            _tabControl.TabPages.Add(tabTCP);

            // Tab RTU
            var tabRTU = new TabPage("📶 RTU / Bluetooth");
            tabRTU.BackColor = ColorScheme.Card;
            tabRTU.Controls.Add(CreateRTUPanel());
            _tabControl.TabPages.Add(tabRTU);

            panel.Controls.Add(_tabControl);

            return panel;
        }

        private Panel CreateTCPPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            int y = 20;

            // IP Address
            var lblIP = new Label
            {
                Text = "IP Address:",
                Location = new Point(20, y),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblIP);

            _txtIP = new TextBox
            {
                Location = new Point(130, y),
                Size = new Size(200, 25),
                Font = new Font("Segoe UI", 10),
                Text = "192.168.1.150"
            };
            panel.Controls.Add(_txtIP);
            y += 40;

            // Port
            var lblPort = new Label
            {
                Text = "Port:",
                Location = new Point(20, y),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblPort);

            _txtPort = new TextBox
            {
                Location = new Point(130, y),
                Size = new Size(200, 25),
                Font = new Font("Segoe UI", 10),
                Text = "1502"
            };
            panel.Controls.Add(_txtPort);
            y += 40;

            // Slave ID
            var lblSlaveID = new Label
            {
                Text = "Slave ID:",
                Location = new Point(20, y),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblSlaveID);

            _txtSlaveID = new TextBox
            {
                Location = new Point(130, y),
                Size = new Size(200, 25),
                Font = new Font("Segoe UI", 10),
                Text = "1"
            };
            panel.Controls.Add(_txtSlaveID);
            y += 60;

            // Connect Button
            _btnConnectTCP = new Button
            {
                Text = "🔌 CONNECT TCP",
                Location = new Point(20, y),
                Size = new Size(310, 50),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = ColorScheme.Success,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnConnectTCP.FlatAppearance.BorderSize = 0;
            _btnConnectTCP.Click += BtnConnectTCP_Click;
            panel.Controls.Add(_btnConnectTCP);
            y += 60;

            // Test Connection
            _btnTestConnection = new Button
            {
                Text = "🧪 TEST CONNECTION",
                Location = new Point(20, y),
                Size = new Size(310, 40),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Card,
                ForeColor = ColorScheme.TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            _btnTestConnection.FlatAppearance.BorderColor = ColorScheme.Border;
            _btnTestConnection.Click += BtnTestConnection_Click;
            panel.Controls.Add(_btnTestConnection);

            return panel;
        }

        private Panel CreateRTUPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            int y = 20;

            // Port Name
            var lblPort = new Label
            {
                Text = "COM Port:",
                Location = new Point(20, y),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblPort);

            _cboPortName = new ComboBox
            {
                Location = new Point(130, y),
                Size = new Size(150, 25),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            panel.Controls.Add(_cboPortName);

            _btnRefreshPorts = new Button
            {
                Text = "🔄",
                Location = new Point(290, y),
                Size = new Size(40, 25),
                Font = new Font("Segoe UI", 10),
                BackColor = ColorScheme.Card,
                ForeColor = ColorScheme.TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            _btnRefreshPorts.Click += (s, e) => RefreshSerialPorts();
            panel.Controls.Add(_btnRefreshPorts);
            y += 40;

            // Baud Rate
            var lblBaud = new Label
            {
                Text = "Baud Rate:",
                Location = new Point(20, y),
                Size = new Size(100, 25),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary
            };
            panel.Controls.Add(lblBaud);

            _cboBaudRate = new ComboBox
            {
                Location = new Point(130, y),
                Size = new Size(200, 25),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cboBaudRate.Items.AddRange(new object[] { 9600, 19200, 38400, 57600, 115200 });
            _cboBaudRate.SelectedIndex = 4; // 115200
            panel.Controls.Add(_cboBaudRate);
            y += 60;

            // Connect Button
            _btnConnectRTU = new Button
            {
                Text = "🔌 CONNECT RTU",
                Location = new Point(20, y),
                Size = new Size(310, 50),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = ColorScheme.Warning,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnConnectRTU.FlatAppearance.BorderSize = 0;
            _btnConnectRTU.Click += BtnConnectRTU_Click;
            panel.Controls.Add(_btnConnectRTU);

            return panel;
        }

        private Panel CreateLogPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            var lblTitle = new Label
            {
                Text = "📝 CONNECTION LOG",
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = ColorScheme.TextPrimary,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = ColorScheme.Card
            };
            panel.Controls.Add(lblTitle);

            _rtxLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                ForeColor = Color.White,
                Font = new Font("Consolas", 9),
                ReadOnly = true,
                BorderStyle = BorderStyle.None
            };
            panel.Controls.Add(_rtxLog);

            return panel;
        }

        private Panel CreateFooter()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorScheme.Panel,
                Padding = new Padding(10)
            };

            _lblConnectionInfo = new Label
            {
                Text = "Not connected",
                Location = new Point(10, 15),
                Size = new Size(300, 30),
                Font = new Font("Segoe UI", 10),
                ForeColor = ColorScheme.TextSecondary
            };
            panel.Controls.Add(_lblConnectionInfo);

            _btnOpenControlPanel = new Button
            {
                Text = "🎮 OPEN CONTROL PANEL",
                Location = new Point(320, 10),
                Size = new Size(200, 40),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                BackColor = ColorScheme.Primary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            _btnOpenControlPanel.FlatAppearance.BorderSize = 0;
            _btnOpenControlPanel.Click += BtnOpenControlPanel_Click;
            panel.Controls.Add(_btnOpenControlPanel);

            _btnDisconnect = new Button
            {
                Text = "❌ DISCONNECT",
                Location = new Point(530, 10),
                Size = new Size(150, 40),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = ColorScheme.Danger,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Enabled = false
            };
            _btnDisconnect.FlatAppearance.BorderSize = 0;
            _btnDisconnect.Click += BtnDisconnect_Click;
            panel.Controls.Add(_btnDisconnect);

            _btnClearLog = new Button
            {
                Text = "🗑️ CLEAR LOG",
                Location = new Point(690, 10),
                Size = new Size(150, 40),
                Font = new Font("Segoe UI", 10),
                BackColor = ColorScheme.Card,
                ForeColor = ColorScheme.TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            _btnClearLog.FlatAppearance.BorderColor = ColorScheme.Border;
            _btnClearLog.Click += (s, e) => _logger.Clear();
            panel.Controls.Add(_btnClearLog);

            return panel;
        }

        // ===== EVENT HANDLERS =====

        private void BtnConnectTCP_Click(object sender, EventArgs e)
        {
            try
            {
                string ip = _txtIP.Text.Trim();
                int port = int.Parse(_txtPort.Text.Trim());
                byte slaveID = byte.Parse(_txtSlaveID.Text.Trim());

                _logger.Info($"Attempting TCP connection to {ip}:{port}...");

                bool success = _modbusManager.ConnectTCP(ip, port, slaveID);

                if (success)
                {
                    _logger.Success("TCP connection established!");
                }
                else
                {
                    _logger.Error("TCP connection failed!");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Connection error: {ex.Message}");
                MessageBox.Show($"Error: {ex.Message}", "Connection Failed",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnConnectRTU_Click(object sender, EventArgs e)
        {
            try
            {
                if (_cboPortName.SelectedItem == null)
                {
                    MessageBox.Show("Please select a COM port", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string portName = _cboPortName.SelectedItem.ToString();
                int baudRate = int.Parse(_cboBaudRate.SelectedItem.ToString());
                byte slaveID = byte.Parse(_txtSlaveID.Text.Trim());

                _logger.Info($"Attempting RTU connection to {portName}@{baudRate}...");

                bool success = _modbusManager.ConnectRTU(portName, baudRate, slaveID);

                if (success)
                {
                    _logger.Success("RTU connection established!");
                }
                else
                {
                    _logger.Error("RTU connection failed!");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Connection error: {ex.Message}");
                MessageBox.Show($"Error: {ex.Message}", "Connection Failed",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnDisconnect_Click(object sender, EventArgs e)
        {
            _modbusManager.Disconnect();
        }

        private void BtnTestConnection_Click(object sender, EventArgs e)
        {
            try
            {
                _logger.Info("Testing connection...");

                bool success = _modbusManager.TestConnection();

                if (success)
                {
                    _logger.Success("✓ Connection test PASSED!");

                    // Try to read some data
                    ushort[] data = _modbusManager.ReadInputRegisters(0, 4);
                    _logger.Info($"Sample data: RPM_M1={data[0]}, RPM_M2={data[1]}");
                }
                else
                {
                    _logger.Error("✗ Connection test FAILED!");
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Test failed: {ex.Message}");
            }
        }

        private void BtnOpenControlPanel_Click(object sender, EventArgs e)
        {
            try
            {
                var frmMain = new FrmMain(_modbusManager);
                frmMain.Show();

                _logger.Info("Control Panel opened");
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to open Control Panel: {ex.Message}");
                MessageBox.Show($"Error: {ex.Message}", "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===== MODBUS MANAGER EVENTS =====

        private void OnConnected(object sender, EventArgs e)
        {
            this.Invoke((Action)(() =>
            {
                _lblStatus.Text = "🟢 CONNECTED";
                _lblStatus.ForeColor = Color.LimeGreen;

                _lblConnectionInfo.Text = _modbusManager.ConnectionInfo;
                _lblConnectionInfo.ForeColor = ColorScheme.Success;

                _btnConnectTCP.Enabled = false;
                _btnConnectRTU.Enabled = false;
                _btnTestConnection.Enabled = true;
                _btnDisconnect.Enabled = true;
                _btnOpenControlPanel.Enabled = true;
            }));
        }

        private void OnDisconnected(object sender, EventArgs e)
        {
            this.Invoke((Action)(() =>
            {
                _lblStatus.Text = "⚫ DISCONNECTED";
                _lblStatus.ForeColor = Color.Orange;

                _lblConnectionInfo.Text = "Not connected";
                _lblConnectionInfo.ForeColor = ColorScheme.TextSecondary;

                _btnConnectTCP.Enabled = true;
                _btnConnectRTU.Enabled = true;
                _btnTestConnection.Enabled = false;
                _btnDisconnect.Enabled = false;
                _btnOpenControlPanel.Enabled = false;
            }));
        }

        private void OnLogMessage(object sender, string message)
        {
            // Logger already handles this
        }

        private void OnError(object sender, string error)
        {
            // Logger already handles this
        }

        // ===== UTILITY =====

        private void RefreshSerialPorts()
        {
            _cboPortName.Items.Clear();
            string[] ports = SerialPort.GetPortNames();

            if (ports.Length > 0)
            {
                _cboPortName.Items.AddRange(ports);
                _cboPortName.SelectedIndex = 0;
                _logger.Info($"Found {ports.Length} COM port(s)");
            }
            else
            {
                _logger.Warning("No COM ports found!");
            }
        }

        private void LoadDefaultSettings()
        {
            // Load from config if needed
        }

        private void FrmModbus_FormClosing(object sender, FormClosingEventArgs e)
        {
            _modbusManager.Disconnect();
            _modbusManager.Dispose();
        }
    }
}