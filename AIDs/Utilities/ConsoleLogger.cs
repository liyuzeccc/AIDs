using System.Text;

namespace AIDs.Utilities;

/// <summary>
/// 控制台日志记录器 - 同时输出到控制台和内存缓冲区
/// </summary>
public sealed class ConsoleLogger : TextWriter
{
    private readonly TextWriter _originalOut;
    private readonly StringBuilder _buffer;
    private readonly object _lock = new();
    private bool _isRecording;

    public override Encoding Encoding => Encoding.UTF8;

    public ConsoleLogger(TextWriter originalOut)
    {
        _originalOut = originalOut;
        _buffer = new StringBuilder();
        _isRecording = true;
    }

    /// <summary>
    /// 是否正在记录
    /// </summary>
    public bool IsRecording
    {
        get => _isRecording;
        set => _isRecording = value;
    }

    /// <summary>
    /// 当前缓冲区大小
    /// </summary>
    public int BufferSize
    {
        get
        {
            lock (_lock)
            {
                return _buffer.Length;
            }
        }
    }

    public override void Write(char value)
    {
        _originalOut.Write(value);
        if (_isRecording)
        {
            lock (_lock)
            {
                _buffer.Append(value);
            }
        }
    }

    public override void Write(string? value)
    {
        _originalOut.Write(value);
        if (_isRecording && value != null)
        {
            lock (_lock)
            {
                _buffer.Append(value);
            }
        }
    }

    public override void WriteLine(string? value)
    {
        _originalOut.WriteLine(value);
        if (_isRecording)
        {
            lock (_lock)
            {
                _buffer.AppendLine(value);
            }
        }
    }

    public override void WriteLine()
    {
        _originalOut.WriteLine();
        if (_isRecording)
        {
            lock (_lock)
            {
                _buffer.AppendLine();
            }
        }
    }

    /// <summary>
    /// 获取所有记录的内容
    /// </summary>
    public string GetContent()
    {
        lock (_lock)
        {
            return _buffer.ToString();
        }
    }

    /// <summary>
    /// 清空缓冲区
    /// </summary>
    public void ClearBuffer()
    {
        lock (_lock)
        {
            _buffer.Clear();
        }
    }

    /// <summary>
    /// 保存日志到文件
    /// </summary>
    /// <param name="filePath">文件路径（可选，默认自动生成）</param>
    /// <returns>保存的文件路径</returns>
    public async Task<string> SaveToFileAsync(string? filePath = null)
    {
        // 确保 logs 目录存在
        var logsDir = Path.Combine(AppContext.BaseDirectory, "logs");
        if (!Directory.Exists(logsDir))
        {
            Directory.CreateDirectory(logsDir);
        }

        // 生成文件名
        if (string.IsNullOrEmpty(filePath))
        {
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            filePath = Path.Combine(logsDir, $"console_{timestamp}.log");
        }
        else if (!Path.IsPathRooted(filePath))
        {
            filePath = Path.Combine(logsDir, filePath);
        }

        // 确保有 .log 扩展名
        if (!filePath.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
        {
            filePath += ".log";
        }

        string content;
        lock (_lock)
        {
            content = _buffer.ToString();
        }

        await File.WriteAllTextAsync(filePath, content, Encoding.UTF8);
        return filePath;
    }

    /// <summary>
    /// 恢复原始控制台输出
    /// </summary>
    public void Restore()
    {
        Console.SetOut(_originalOut);
    }
}
