using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace RobotControlSystem.Utils
{
    /// <summary>
    /// Logger utility - ghi log ra file và RichTextBox
    /// </summary>
    public class Logger
    {
        private RichTextBox _richTextBox;
        private string _logFilePath;
        private bool _enableFileLogging;
        private readonly object _lock = new object();

        public enum LogLevel
        {
            Debug,
            Info,
            Warning,
            Error,
            Success
        }

        // Properties
        public bool AutoScroll { get; set; } = true;
        public int MaxLines { get; set; } = 1000;

        // Constructor
        public Logger(RichTextBox richTextBox = null, bool enableFileLogging = false)
        {
            _richTextBox = richTextBox;
            _enableFileLogging = enableFileLogging;

            if (_enableFileLogging)
            {
                string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "logs");
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);

                _logFilePath = Path.Combine(folder, $"log_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            }
        }

        // ===== PUBLIC METHODS =====

        public void Debug(string message)
        {
            Log(message, LogLevel.Debug);
        }

        public void Info(string message)
        {
            Log(message, LogLevel.Info);
        }

        public void Warning(string message)
        {
            Log(message, LogLevel.Warning);
        }

        public void Error(string message)
        {
            Log(message, LogLevel.Error);
        }

        public void Success(string message)
        {
            Log(message, LogLevel.Success);
        }

        // ===== MAIN LOG METHOD =====

        public void Log(string message, LogLevel level = LogLevel.Info)
        {
            try
            {
                string timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                string levelStr = GetLevelString(level);
                string fullMessage = $"[{timestamp}] {levelStr} {message}";

                // Log to file
                if (_enableFileLogging)
                {
                    lock (_lock)
                    {
                        File.AppendAllText(_logFilePath, fullMessage + Environment.NewLine);
                    }
                }

                // Log to RichTextBox
                if (_richTextBox != null && !_richTextBox.IsDisposed)
                {
                    if (_richTextBox.InvokeRequired)
                    {
                        _richTextBox.Invoke(new Action(() => AppendToRichTextBox(fullMessage, level)));
                    }
                    else
                    {
                        AppendToRichTextBox(fullMessage, level);
                    }
                }
            }
            catch
            {
                // Ignore errors in logger
            }
        }

        // ===== PRIVATE METHODS =====

        private void AppendToRichTextBox(string message, LogLevel level)
        {
            try
            {
                // Limit lines
                if (_richTextBox.Lines.Length > MaxLines)
                {
                    _richTextBox.Clear();
                }

                // Set color based on level
                Color color = GetLevelColor(level);

                _richTextBox.SelectionStart = _richTextBox.TextLength;
                _richTextBox.SelectionLength = 0;
                _richTextBox.SelectionColor = color;
                _richTextBox.AppendText(message + Environment.NewLine);
                _richTextBox.SelectionColor = _richTextBox.ForeColor;

                // Auto scroll
                if (AutoScroll)
                {
                    _richTextBox.SelectionStart = _richTextBox.Text.Length;
                    _richTextBox.ScrollToCaret();
                }
            }
            catch
            {
                // Ignore
            }
        }

        private string GetLevelString(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Debug: return "[DEBUG]";
                case LogLevel.Info: return "[INFO]";
                case LogLevel.Warning: return "[WARN]";
                case LogLevel.Error: return "[ERROR]";
                case LogLevel.Success: return "[OK]";
                default: return "[INFO]";
            }
        }

        private Color GetLevelColor(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Debug: return Color.Gray;
                case LogLevel.Info: return Color.White;
                case LogLevel.Warning: return Color.Orange;
                case LogLevel.Error: return Color.Red;
                case LogLevel.Success: return Color.LimeGreen;
                default: return Color.White;
            }
        }

        // ===== UTILITY METHODS =====

        public void Clear()
        {
            if (_richTextBox != null && !_richTextBox.IsDisposed)
            {
                if (_richTextBox.InvokeRequired)
                    _richTextBox.Invoke(new Action(() => _richTextBox.Clear()));
                else
                    _richTextBox.Clear();
            }
        }

        public void SaveToFile(string filePath)
        {
            try
            {
                if (_richTextBox != null && !_richTextBox.IsDisposed)
                {
                    File.WriteAllText(filePath, _richTextBox.Text);
                }
            }
            catch (Exception ex)
            {
                Error($"Failed to save log: {ex.Message}");
            }
        }

        public string GetLogFilePath()
        {
            return _logFilePath;
        }
    }
}