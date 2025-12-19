using System;
using System.IO.Ports;
using System.Net.Sockets;
using System.Threading;
using NModbus;

namespace RobotControlSystem.Core
{
    /// <summary>
    /// Quản lý kết nối Modbus TCP/RTU với auto-reconnect
    /// </summary>
    public class ModbusManager : IDisposable
    {
        // Connection type
        public enum ConnectionType
        {
            None,
            TCP,
            RTU
        }

        // Properties
        public ConnectionType CurrentConnectionType { get; private set; }
        public bool IsConnected { get; private set; }
        public string ConnectionInfo { get; private set; }

        // Modbus objects
        private IModbusMaster _master;
        private TcpClient _tcpClient;
        private SerialPort _serialPort;
        private readonly ModbusFactory _factory = new ModbusFactory();

        // Settings
        public string TCP_IP { get; set; } = "192.168.1.150";
        public int TCP_Port { get; set; } = 1502;
        public byte SlaveID { get; set; } = 1;

        public string RTU_PortName { get; set; } = "COM3";
        public int RTU_BaudRate { get; set; } = 115200;
        public Parity RTU_Parity { get; set; } = Parity.None;
        public int RTU_DataBits { get; set; } = 8;
        public StopBits RTU_StopBits { get; set; } = StopBits.One;

        // Auto-reconnect
        private bool _autoReconnect = false;
        private Thread _reconnectThread;
        private int _reconnectInterval = 5000; // ms

        // Events
        public event EventHandler Connected;
        public event EventHandler Disconnected;
        public event EventHandler<string> LogMessage;
        public event EventHandler<string> ErrorOccurred;

        // Lock
        private readonly object _lock = new object();

        // ===== CONSTRUCTOR =====

        public ModbusManager()
        {
            CurrentConnectionType = ConnectionType.None;
            IsConnected = false;
        }

        // ===== TCP CONNECTION =====

        /// <summary>
        /// Kết nối TCP
        /// </summary>
        public bool ConnectTCP(string ip, int port, byte slaveID = 1)
        {
            try
            {
                Disconnect(); // Disconnect existing

                TCP_IP = ip;
                TCP_Port = port;
                SlaveID = slaveID;

                LogMessage?.Invoke(this, $"Connecting to TCP {ip}:{port}...");

                _tcpClient = new TcpClient();
                _tcpClient.ReceiveTimeout = 2000;
                _tcpClient.SendTimeout = 2000;
                _tcpClient.Connect(ip, port);

                _master = _factory.CreateMaster(_tcpClient);
                _master.Transport.ReadTimeout = 2000;
                _master.Transport.WriteTimeout = 2000;
                _master.Transport.Retries = 1;

                CurrentConnectionType = ConnectionType.TCP;
                IsConnected = true;
                ConnectionInfo = $"TCP {ip}:{port} (Slave {slaveID})";

                LogMessage?.Invoke(this, $"✓ Connected: {ConnectionInfo}");
                Connected?.Invoke(this, EventArgs.Empty);

                return true;
            }
            catch (Exception ex)
            {
                string error = $"TCP connection failed: {ex.Message}";
                ErrorOccurred?.Invoke(this, error);
                LogMessage?.Invoke(this, $"✗ {error}");
                Disconnect();
                return false;
            }
        }

        // ===== RTU CONNECTION =====

        /// <summary>
        /// Kết nối RTU (Bluetooth SPP)
        /// </summary>
        public bool ConnectRTU(string portName, int baudRate = 115200, byte slaveID = 1)
        {
            try
            {
                Disconnect(); // Disconnect existing

                RTU_PortName = portName;
                RTU_BaudRate = baudRate;
                SlaveID = slaveID;

                LogMessage?.Invoke(this, $"Connecting to RTU {portName}@{baudRate}...");

                _serialPort = new SerialPort
                {
                    PortName = portName,
                    BaudRate = baudRate,
                    DataBits = RTU_DataBits,
                    Parity = RTU_Parity,
                    StopBits = RTU_StopBits,
                    Handshake = Handshake.None,
                    ReadTimeout = 2000,
                    WriteTimeout = 2000,
                    DtrEnable = true,
                    RtsEnable = true
                };

                _serialPort.Open();

                _master = _factory.CreateRtuMaster((NModbus.IO.IStreamResource)_serialPort);
                _master.Transport.ReadTimeout = 2000;
                _master.Transport.WriteTimeout = 2000;
                _master.Transport.Retries = 1;
                _master.Transport.WaitToRetryMilliseconds = 150;

                CurrentConnectionType = ConnectionType.RTU;
                IsConnected = true;
                ConnectionInfo = $"RTU {portName}@{baudRate} (Slave {slaveID})";

                LogMessage?.Invoke(this, $"✓ Connected: {ConnectionInfo}");
                Connected?.Invoke(this, EventArgs.Empty);

                return true;
            }
            catch (Exception ex)
            {
                string error = $"RTU connection failed: {ex.Message}";
                ErrorOccurred?.Invoke(this, error);
                LogMessage?.Invoke(this, $"✗ {error}");
                Disconnect();
                return false;
            }
        }

        // ===== DISCONNECT =====

        /// <summary>
        /// Ngắt kết nối
        /// </summary>
        public void Disconnect()
        {
            try
            {
                _autoReconnect = false;

                if (_reconnectThread != null && _reconnectThread.IsAlive)
                {
                    _reconnectThread.Abort();
                    _reconnectThread = null;
                }

                _master?.Dispose();
                _master = null;

                _tcpClient?.Close();
                _tcpClient = null;

                if (_serialPort != null && _serialPort.IsOpen)
                {
                    _serialPort.Close();
                }
                _serialPort?.Dispose();
                _serialPort = null;

                bool wasConnected = IsConnected;

                IsConnected = false;
                CurrentConnectionType = ConnectionType.None;
                ConnectionInfo = "Not connected";

                if (wasConnected)
                {
                    LogMessage?.Invoke(this, "✓ Disconnected");
                    Disconnected?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, $"Disconnect error: {ex.Message}");
            }
        }

        // ===== AUTO RECONNECT =====

        /// <summary>
        /// Bật auto-reconnect
        /// </summary>
        public void EnableAutoReconnect(int intervalMs = 5000)
        {
            _reconnectInterval = intervalMs;
            _autoReconnect = true;

            if (_reconnectThread == null || !_reconnectThread.IsAlive)
            {
                _reconnectThread = new Thread(AutoReconnectLoop);
                _reconnectThread.IsBackground = true;
                _reconnectThread.Start();
            }
        }

        /// <summary>
        /// Tắt auto-reconnect
        /// </summary>
        public void DisableAutoReconnect()
        {
            _autoReconnect = false;
        }

        private void AutoReconnectLoop()
        {
            while (_autoReconnect)
            {
                Thread.Sleep(_reconnectInterval);

                if (!IsConnected && _autoReconnect)
                {
                    LogMessage?.Invoke(this, "⟳ Auto-reconnecting...");

                    if (CurrentConnectionType == ConnectionType.TCP)
                    {
                        ConnectTCP(TCP_IP, TCP_Port, SlaveID);
                    }
                    else if (CurrentConnectionType == ConnectionType.RTU)
                    {
                        ConnectRTU(RTU_PortName, RTU_BaudRate, SlaveID);
                    }
                }
            }
        }

        // ===== TEST CONNECTION =====

        /// <summary>
        /// Test kết nối bằng cách đọc 1 register
        /// </summary>
        public bool TestConnection()
        {
            try
            {
                if (!IsConnected || _master == null)
                    return false;

                lock (_lock)
                {
                    // Try to read 1 input register
                    ushort[] test = _master.ReadInputRegisters(SlaveID, 0, 1);
                    return test != null && test.Length > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        // ===== READ/WRITE METHODS =====

        /// <summary>
        /// Đọc Input Registers
        /// </summary>
        public ushort[] ReadInputRegisters(ushort startAddress, ushort count)
        {
            if (!IsConnected || _master == null)
                throw new InvalidOperationException("Not connected");

            lock (_lock)
            {
                return _master.ReadInputRegisters(SlaveID, startAddress, count);
            }
        }

        /// <summary>
        /// Đọc Holding Registers
        /// </summary>
        public ushort[] ReadHoldingRegisters(ushort startAddress, ushort count)
        {
            if (!IsConnected || _master == null)
                throw new InvalidOperationException("Not connected");

            lock (_lock)
            {
                return _master.ReadHoldingRegisters(SlaveID, startAddress, count);
            }
        }

        /// <summary>
        /// Ghi Single Register
        /// </summary>
        public void WriteSingleRegister(ushort address, ushort value)
        {
            if (!IsConnected || _master == null)
                throw new InvalidOperationException("Not connected");

            lock (_lock)
            {
                _master.WriteSingleRegister(SlaveID, address, value);
            }
        }

        /// <summary>
        /// Ghi Multiple Registers
        /// </summary>
        public void WriteMultipleRegisters(ushort startAddress, ushort[] values)
        {
            if (!IsConnected || _master == null)
                throw new InvalidOperationException("Not connected");

            lock (_lock)
            {
                _master.WriteMultipleRegisters(SlaveID, startAddress, values);
            }
        }

        /// <summary>
        /// Đọc Coils
        /// </summary>
        public bool[] ReadCoils(ushort startAddress, ushort count)
        {
            if (!IsConnected || _master == null)
                throw new InvalidOperationException("Not connected");

            lock (_lock)
            {
                return _master.ReadCoils(SlaveID, startAddress, count);
            }
        }

        /// <summary>
        /// Ghi Single Coil
        /// </summary>
        public void WriteSingleCoil(ushort address, bool value)
        {
            if (!IsConnected || _master == null)
                throw new InvalidOperationException("Not connected");

            lock (_lock)
            {
                _master.WriteSingleCoil(SlaveID, address, value);
            }
        }

        // ===== GET MASTER =====

        /// <summary>
        /// Lấy IModbusMaster để sử dụng trực tiếp
        /// </summary>
        public IModbusMaster GetMaster()
        {
            return _master;
        }

        // ===== DISPOSE =====

        public void Dispose()
        {
            Disconnect();
        }
    }
}