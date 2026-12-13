using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LogDataSrv;

/// <summary>
/// 直译台湾 LogDataMain.pas（Source\LogDataSrv）：
/// UDP 收日志文本 → 每 10 秒追加写入 baseDir\yyyy-mm-dd\Log-HHhMMm.txt，
/// 行内容为「收到的字节 + TAB + yyyy-mm-dd hh:mm:ss + CRLF」。
///
/// 与 Delphi 原文的一致点：
///   1) 缓冲区每 10 秒冲刷一次（Timer1.Interval = 10000），首刷在启动后 10 秒；
///   2) 目录名 = baseDir + yyyy-mm-dd，文件名 = Log-&lt;两位时&gt;h&lt;两位分钟段&gt;m.txt；
///   3) 落盘是**原始字节**——Delphi 里 TmpStr 是 AnsiString，WriteLn 不做编码转换，
///      所以这里不解码不转码，直接写 UDP 载荷，时间戳按 ASCII 写，行尾固定 CRLF；
///   4) 配置来自 .\logdata.ini 的 [setup]：basedir / caption / port；
///   5) 缓冲区空时直接 return，不建目录、不建文件。
///
/// 与原文的差别（都是为了脱离 TForm 并能跨平台，不改变落盘内容）：
///   - 没有 Label3/Label4 与窗体标题，改为控制台输出；
///   - 目录分隔符用 Path.DirectorySeparatorChar，配了 Windows 风格 '\' 的相对路径
///     在 Linux 上会转成 '/'；
///   - ini 查找顺序 CWD → 程序目录，且大小写都试（Linux 区分大小写，部署件实际叫
///     LogData.ini，原文写死 '.\logdata.ini'）；
///   - 写盘失败时不丢数据，留在缓冲区下个周期重试；
///   - 缓冲区加锁（原文 Timer 与 NMUDP 回调同线程，转成 .NET 后是两个线程）。
/// </summary>
internal sealed class LogDataService
{
    /// <summary>台湾 LogBaseDir 的初值 'D:\'；Linux 下 'D:\' 无意义，改用程序目录下的 Log\。</summary>
    private const string DefaultBaseDirWindows = "D:\\";
    private const string DefaultBaseDirUnix = "./Log/";
    private const int DefaultPort = 10000;

    /// <summary>缓冲区上限，只防写盘长期失败时内存无限涨。</summary>
    private const int MaxPending = 100000;

    private static readonly byte[] Tab = { 0x09 };
    private static readonly byte[] CrLf = { 0x0D, 0x0A };

    private readonly object _sync = new object();
    private readonly object _consoleSync = new object();
    private readonly List<byte[]> _logList = new List<byte[]>();

    private string _iniPath = "";
    private string _baseDir = DefaultBaseDirWindows;
    private string _caption = "";
    private int _port = DefaultPort;

    private UdpClient? _udp;
    private CancellationTokenSource? _cts;
    private Timer? _timer;
    private Task? _receiveTask;
    private long _received;
    private bool _stopping;

    public void Start()
    {
        LoadConfig();

        _udp = new UdpClient(new IPEndPoint(IPAddress.Any, _port));

        Say("LogDataServer" + (_caption.Length > 0 ? " (" + _caption + ")" : ""));
        Say("配置文件: " + (_iniPath.Length > 0 ? _iniPath : "（未找到，使用默认值）"));
        Say("日志根目录: " + _baseDir);
        Say("监听: UDP 0.0.0.0:" + _port);

        _cts = new CancellationTokenSource();
        _receiveTask = Task.Run(() => ReceiveLoop(_cts.Token));

        // 原文 Timer1.Interval = 10000 且默认启用：首个 Tick 在 10 秒后
        _timer = new Timer(_ => SafeWriteLogs(), null, 10000, 10000);
    }

    public void Stop()
    {
        if (_stopping) return;
        _stopping = true;

        try { _timer?.Dispose(); } catch { }
        try { _cts?.Cancel(); } catch { }
        try { _udp?.Close(); } catch { }
        try { _udp?.Dispose(); } catch { }
        try { _receiveTask?.Wait(2000); } catch { }

        SafeWriteLogs();   // 退出前把剩余内容落盘（对应 FormDestroy 之后进程结束前的最后状态）
        Say("已停止，累计接收 " + Interlocked.Read(ref _received) + " 条");
    }

    // ===== 配置 =====
    private void LoadConfig()
    {
        _iniPath = FindIni();

        if (_iniPath.Length > 0)
        {
            var ini = new IniFile(_iniPath);
            _baseDir = ini.ReadString("setup", "basedir", DefaultBaseDir);
            _caption = ini.ReadString("setup", "caption", "");
            _port = ini.ReadInteger("setup", "port", DefaultPort);
        }
        else
        {
            _baseDir = DefaultBaseDir;
        }

        _baseDir = NormalizeBaseDir(_baseDir);
    }

    private static string DefaultBaseDir =>
        OperatingSystem.IsWindows() ? DefaultBaseDirWindows : DefaultBaseDirUnix;

    /// <summary>
    /// 原文是 baseDir + 日期直接拼字符串（配置里 basedir 自带结尾反斜杠），
    /// 这里统一补结尾分隔符，行为等价；Linux 上把 '\' 换成 '/'。
    /// </summary>
    private static string NormalizeBaseDir(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return DefaultBaseDir;

        string s = dir!.Trim();
        if (!OperatingSystem.IsWindows())
            s = s.Replace('\\', Path.DirectorySeparatorChar);

        if (!s.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) &&
            !s.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal))
        {
            s += Path.DirectorySeparatorChar;
        }
        return s;
    }

    /// <summary>原文 '.\logdata.ini'；先查工作目录再查程序目录，大小写两种都试。</summary>
    private static string FindIni()
    {
        string[] names = { "logdata.ini", "LogData.ini" };
        string[] roots = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };

        foreach (var root in roots)
        {
            foreach (var name in names)
            {
                string p = Path.Combine(root, name);
                if (File.Exists(p)) return p;
            }
        }
        return "";
    }

    // ===== 接收 =====
    private async Task ReceiveLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _udp != null)
        {
            UdpReceiveResult result;
            try
            {
                result = await _udp.ReceiveAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                if (ct.IsCancellationRequested) break;
                Say("接收失败: " + ex.SocketErrorCode);
                continue;
            }
            catch (Exception ex)
            {
                if (ct.IsCancellationRequested) break;
                Say("接收异常: " + ex.Message);
                continue;
            }

            byte[] payload = result.Buffer;
            Interlocked.Increment(ref _received);

            lock (_sync)
            {
                if (_logList.Count >= MaxPending)
                {
                    _logList.RemoveAt(0);   // 极端情况丢最旧一条，避免内存失控
                }
                _logList.Add(payload);
            }
        }
    }

    // ===== 落盘 =====
    private void SafeWriteLogs()
    {
        try { WriteLogs(); }
        catch (Exception ex) { Say("写日志失败（下个周期重试）: " + ex.Message); }
    }

    public void WriteLogs()
    {
        byte[][] items;
        lock (_sync)
        {
            if (_logList.Count == 0) return;      // 原文：LogList.Count = 0 直接 exit
            items = _logList.ToArray();
        }

        DateTime now = DateTime.Now;
        string dirname = Path.Combine(_baseDir, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        if (!Directory.Exists(dirname))
            Directory.CreateDirectory(dirname);

        string IntTo_Str(int val) => val < 10 ? "0" + val.ToString(CultureInfo.InvariantCulture)
                                            : val.ToString(CultureInfo.InvariantCulture);

        string flname = Path.Combine(dirname,
            "Log-" + IntTo_Str(now.Hour) + "h" + IntTo_Str(now.Minute / 10 * 10) + "m.txt");

        byte[] stamp = Encoding.ASCII.GetBytes(now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        int written = 0;

        try
        {
            using (var fs = new FileStream(flname, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
            {
                for (int i = 0; i < items.Length; i++)
                {
                    var item = items[i];
                    if (item.Length > 0) fs.Write(item, 0, item.Length);
                    fs.Write(Tab, 0, Tab.Length);         // 原文 #9
                    fs.Write(stamp, 0, stamp.Length);
                    fs.Write(CrLf, 0, CrLf.Length);
                    written++;
                }
            }
        }
        finally
        {
            if (written > 0)
            {
                lock (_sync)
                {
                    int remove = Math.Min(written, _logList.Count);
                    _logList.RemoveRange(0, remove);
                }
            }
        }

        Say(now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + Path.GetFileName(flname) + "  +" + written);
    }

    private void Say(string msg)
    {
        lock (_consoleSync)
        {
            try { Console.WriteLine(msg); } catch { }
        }
    }
}
