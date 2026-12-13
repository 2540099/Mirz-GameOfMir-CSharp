using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace MirConsole;

public class MainForm : Form
{
    // Windows API - 窗口嵌入
    [DllImport("user32.dll")]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);
    [DllImport("user32.dll")]
    private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")]
    private static extern bool UpdateWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    // 枚举窗口委托
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const int WS_CHILD = 0x40000000;
    private const int WS_BORDER = 0x00800000;
    private const int WS_DLGFRAME = 0x00400000;
    private const int WS_CAPTION = WS_BORDER | WS_DLGFRAME;
    private const int WS_SYSMENU = 0x00080000;
    private const int WS_THICKFRAME = 0x00040000;
    private const int WS_MINIMIZEBOX = 0x00020000;
    private const int WS_MAXIMIZEBOX = 0x00010000;
    private const int WS_EX_APPWINDOW = 0x00040000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOZORDER = 0x0004;

    private List<IntPtr> GetProcessWindows(int processId)
    {
        List<(IntPtr hwnd, int area)> windows = new List<(IntPtr, int)>();
        
        EnumWindows((hWnd, lParam) =>
        {
            GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == processId && IsWindowVisible(hWnd))
            {
                RECT rect;
                GetWindowRect(hWnd, out rect);
                int w = rect.Right - rect.Left;
                int h = rect.Bottom - rect.Top;
                int area = w * h;
                
                // 只要窗口有一定大小就保留
                if (w > 50 && h > 50)
                {
                    windows.Add((hWnd, area));
                }
            }
            return true;
        }, IntPtr.Zero);

        // 按面积从大到小排序，返回最大的几个窗口
        windows.Sort((a, b) => b.area.CompareTo(a.area));
        return windows.Select(w => w.hwnd).ToList();
    }

    private string serverPath = @"C:\mirserver";
    private string gameName = "魔界传奇";
    private int loginPort = 7000;
    private int gatePort = 7100;
    private string innerIP = "127.0.0.1";
    private string outerIP = "127.0.0.1";
    private string restartTime = ""; // 定时重启时间 HH:mm，空=不启用

    private ToolStrip toolStrip;
    private StatusStrip statusStrip;
    private ToolStripStatusLabel statusLabel;

    private Process[] processes = new Process[7];
    private IntPtr[] windowHandles = new IntPtr[7];
    private string[] processNames = { "DBServer", "LoginSrv", "M2Server", "SelGate", "LoginGate", "RunGate", "LogDataServer" };
    private string[] processFiles = new string[] { 
        @"C:\mirserver\Mud2\DBSrv200\DBServer.exe", 
        @"C:\mirserver\Mud2\LogSrv\LoginSrv.exe", 
        @"C:\mirserver\Mir200\M2Server.exe", 
        @"C:\mirserver\gate_server\SelChrGate\Gate30.exe", 
        @"C:\mirserver\gate_server\LoginGate\LoginGate.exe", 
        @"C:\mirserver\gate_server\RunGate\RunGate.exe", 
        @"C:\mirserver\gamelog\LogDataSrv\LogDataServer.exe" 
    };

    private bool started = false;
    private bool stopping = false; // 标记是否主动关闭，避免崩溃自动重启误触发
    private System.Windows.Forms.Timer? monitorTimer; // 进程状态监控
    private System.Windows.Forms.Timer? scheduleTimer; // 定时重启
    private DateTime scheduledRestartTime; // 定时重启时间
    private ToolStripStatusLabel[]? statusLights; // 7个状态指示灯

    public MainForm()
    {
        Text = "传奇服务端控制台";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(1200, 800);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        MinimumSize = new Size(800, 600);
        IsMdiContainer = true;
        BackColor = Color.FromArgb(30, 30, 30);

        LoadConfig();
        BuildUI();
        StartScheduleTimer();
    }

    private void BuildUI()
    {
        // 工具栏
        toolStrip = new ToolStrip();
        toolStrip.BackColor = Color.White;
        toolStrip.Padding = new Padding(4, 2, 4, 2);

        var btnStart = new ToolStripButton("一键启动", null, OnStartAll);
        var btnStop = new ToolStripButton("一键关闭", null, OnStopAll);
        var sep1 = new ToolStripSeparator();
        var btnTile = new ToolStripButton("平铺窗口", null, OnTileWindows);
        var btnCascade = new ToolStripButton("层叠窗口", null, OnCascadeWindows);
        var btnMinAll = new ToolStripButton("全部最小化", null, OnMinimizeAll);
        var sep2 = new ToolStripSeparator();
        var btnSettings = new ToolStripButton("设置", null, OnSettings);
        var sep3 = new ToolStripSeparator();
        var btnAbout = new ToolStripButton("关于", null, (s, e) => { using var dlg = new AboutForm(); dlg.ShowDialog(); });

        toolStrip.Items.AddRange(new ToolStripItem[] { btnStart, btnStop, sep1, btnTile, btnCascade, btnMinAll, sep2, btnSettings, sep3, btnAbout });
        Controls.Add(toolStrip);

        // 状态栏
        statusStrip = new StatusStrip();
        statusStrip.ForeColor = Color.Black;
        statusStrip.SizingGrip = false;
        statusStrip.BackColor = SystemColors.Control;
        statusLabel = new ToolStripStatusLabel("就绪");
        statusLabel.BackColor = SystemColors.Control;
        statusStrip.Items.Add(statusLabel);
        statusStrip.Items.Add(new ToolStripSeparator());

        // 7个进程状态指示灯
        statusLights = new ToolStripStatusLabel[7];
        for (int i = 0; i < 7; i++)
        {
            statusLights[i] = new ToolStripStatusLabel("● " + processNames[i]);
            statusLights[i].ForeColor = Color.Gray;
            statusLights[i].BackColor = SystemColors.Control;
            statusLights[i].ToolTipText = processNames[i] + "：未运行";
            statusStrip.Items.Add(statusLights[i]);
        }
        Controls.Add(statusStrip);
    }

    private void OnStartAll(object sender, EventArgs e)
    {
        if (started) return;
        started = true;
        statusLabel.Text = "正在清理残留进程...";

        // 先杀掉所有同名残留进程
        for (int i = 0; i < 7; i++)
        {
            try
            {
                string exeName = Path.GetFileNameWithoutExtension(processFiles[i]);
                var procs = Process.GetProcessesByName(exeName);
                foreach (var p in procs)
                {
                    if (p.Id != Environment.ProcessId)
                    {
                        p.Kill();
                        p.WaitForExit(2000);
                    }
                }
            }
            catch { }
        }

        statusLabel.Text = "正在启动服务端...";
        IntPtr mdiClientHandle = GetMdiClientHandle();

        // 异步启动并嵌入，不阻塞 UI
        Task.Run(() =>
        {
            for (int i = 0; i < 7; i++)
            {
                try
                {
                    string exePath = processFiles[i];
                    if (!File.Exists(exePath))
                    {
                        this.Invoke(() => AppendStatus($"[{processNames[i]}] 文件不存在"));
                        continue;
                    }

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = exePath;
                    psi.WorkingDirectory = Path.GetDirectoryName(exePath);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = false;

                    processes[i] = Process.Start(psi);
                    this.Invoke(() => AppendStatus($"[{processNames[i]}] 进程已启动"));

                    // 等待 2 秒让主窗口创建好
                    Thread.Sleep(2000);

                    // 高频轮询找主窗口（最多再等 3 秒）
                    IntPtr hwnd = IntPtr.Zero;
                    for (int retry = 0; retry < 30; retry++)
                    {
                        Thread.Sleep(100);
                        processes[i].Refresh();
                        if (processes[i].HasExited) break;

                        List<IntPtr> windows = GetProcessWindows(processes[i].Id);
                        if (windows.Count > 0)
                        {
                            hwnd = windows[0]; // 最大的窗口就是主窗口
                            break;
                        }
                    }

                    if (hwnd != IntPtr.Zero)
                    {
                        this.Invoke(() =>
                        {
                            SetParent(hwnd, mdiClientHandle);
                            windowHandles[i] = hwnd;
                            MoveWindow(hwnd, 0, 0, 400, 300, true);
                            ShowWindow(hwnd, 3);
                            InvalidateRect(hwnd, IntPtr.Zero, true);
                            UpdateWindow(hwnd);
                            AppendStatus($"[{processNames[i]}] 已嵌入");
                        });
                    }
                }
                catch (Exception ex)
                {
                    this.Invoke(() => AppendStatus($"[{processNames[i]}] 失败: {ex.Message}"));
                }
            }

            // 所有进程处理完后，延迟 1 秒自动平铺
            Thread.Sleep(1000);
            this.Invoke(() =>
            {
                OnTileWindows(null, null);
                statusLabel.Text = "服务端启动完成";
                StartMonitor(); // 启动崩溃监控
            });
        });
    }

    private void StartMonitor()
    {
        monitorTimer?.Stop();
        monitorTimer = new System.Windows.Forms.Timer();
        monitorTimer.Interval = 3000; // 每3秒检查一次
        monitorTimer.Tick += (s, e) =>
        {
            for (int i = 0; i < 7; i++)
            {
                if (processes[i] == null) continue;
                try { processes[i].Refresh(); } catch { }

                bool isRunning = !processes[i].HasExited;
                UpdateStatusLight(i, isRunning);

                // 崩溃自动重启（不是主动关闭的情况下）
                if (!isRunning && !stopping)
                {
                    AppendStatus($"[{processNames[i]}] 意外退出，自动重启...");
                    RestartProcess(i);
                }
            }
        };
        monitorTimer.Start();
    }

    private void UpdateStatusLight(int index, bool isRunning)
    {
        if (statusLights == null) return;
        if (isRunning)
        {
            statusLights[index].ForeColor = Color.Green;
            statusLights[index].ToolTipText = $"{processNames[index]}：运行中";
        }
        else
        {
            statusLights[index].ForeColor = Color.Gray;
            statusLights[index].ToolTipText = $"{processNames[index]}：未运行";
        }
    }

    private void RestartProcess(int index)
    {
        try
        {
            string exePath = processFiles[index];
            if (!File.Exists(exePath)) return;

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exePath;
            psi.WorkingDirectory = Path.GetDirectoryName(exePath);
            psi.UseShellExecute = false;

            processes[index] = Process.Start(psi);
            AppendStatus($"[{processNames[index]}] 已自动重启");
        }
        catch (Exception ex)
        {
            AppendStatus($"[{processNames[index]}] 自动重启失败: {ex.Message}");
        }
    }

    private void StartScheduleTimer()
    {
        scheduleTimer?.Stop();
        if (string.IsNullOrEmpty(restartTime)) return;

        scheduleTimer = new System.Windows.Forms.Timer();
        scheduleTimer.Interval = 60000; // 每分钟检查一次
        scheduleTimer.Tick += (s, e) =>
        {
            if (!started || stopping) return;

            // 解析时间 HH:mm
            if (TimeOnly.TryParse(restartTime, out var targetTime))
            {
                var now = TimeOnly.FromDateTime(DateTime.Now);
                // 每分钟检查，误差在1分钟内就触发
                if (Math.Abs((now - targetTime).TotalMinutes) < 1)
                {
                    AppendStatus($"到定时重启时间 {restartTime}，正在重启服务端...");
                    OnStopAll(null, null);
                    Thread.Sleep(2000);
                    stopping = false;
                    started = false;
                    OnStartAll(null, null);
                }
            }
        };
        scheduleTimer.Start();
    }

    private IntPtr GetMdiClientHandle()
    {
        // 找到 MDI 客户区窗口句柄
        foreach (Control ctrl in Controls)
        {
            if (ctrl is MdiClient)
                return ctrl.Handle;
        }
        return IntPtr.Zero;
    }

    private void OnStopAll(object sender, EventArgs e)
    {
        if (!started) return;
        started = false;
        stopping = true; // 标记主动关闭，不触发自动重启
        monitorTimer?.Stop();
        statusLabel.Text = "正在关闭服务端...";

        for (int i = 6; i >= 0; i--)
        {
            try
            {
                if (processes[i] != null && !processes[i].HasExited)
                {
                    processes[i].Kill();
                    processes[i].WaitForExit(2000);
                    AppendStatus($"[{processNames[i]}] 已关闭");
                }
                UpdateStatusLight(i, false);
            }
            catch (Exception ex)
            {
                AppendStatus($"[{processNames[i]}] 关闭失败: {ex.Message}");
            }
        }
        statusLabel.Text = "服务端已关闭";
    }

    private void OnTileWindows(object sender, EventArgs e)
    {
        IntPtr mdiClient = GetMdiClientHandle();
        if (mdiClient == IntPtr.Zero) return;

        // 获取 MDI 客户区大小
        int mdiWidth = ClientSize.Width;
        int mdiHeight = ClientSize.Height - toolStrip.Height - statusStrip.Height;

        // 计算行列：4列 x 2行（7个窗口）
        int cols = 4;
        int rows = 2;
        int cellW = mdiWidth / cols;
        int cellH = mdiHeight / rows;

        int idx = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                if (idx >= 7) break;
                if (windowHandles[idx] != IntPtr.Zero)
                {
                    MoveWindow(windowHandles[idx], col * cellW, row * cellH, cellW, cellH, true);
                }
                idx++;
            }
        }
        AppendStatus("窗口已平铺");
    }

    private void OnCascadeWindows(object sender, EventArgs e)
    {
        // 层叠排列
        int offset = 30;
        for (int i = 0; i < 7; i++)
        {
            if (windowHandles[i] != IntPtr.Zero)
            {
                MoveWindow(windowHandles[i], i * offset, i * offset, 800, 600, true);
            }
        }
        AppendStatus("窗口已层叠");
    }

    private void OnMinimizeAll(object sender, EventArgs e)
    {
        for (int i = 0; i < 7; i++)
        {
            try
            {
                if (windowHandles[i] != IntPtr.Zero)
                {
                    ShowWindow(windowHandles[i], 6); // SW_MINIMIZE
                }
            }
            catch { }
        }
        AppendStatus("全部最小化");
    }

    private void OnSettings(object sender, EventArgs e)
    {
        using SettingsForm dlg = new SettingsForm(gameName, loginPort, gatePort, innerIP, outerIP, restartTime, processFiles);
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            gameName = dlg.GameName;
            loginPort = dlg.LoginPort;
            gatePort = dlg.GatePort;
            innerIP = dlg.InnerIP;
            outerIP = dlg.OuterIP;
            restartTime = dlg.RestartTime;
            for (int i = 0; i < 7; i++)
                processFiles[i] = dlg.ProcessPaths[i];
            SaveConfig();
            StartScheduleTimer(); // 重新启动定时检查
            AppendStatus("设置已保存");
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (started && WindowState != FormWindowState.Minimized)
        {
            OnTileWindows(null, null);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // 关闭前确认：只要点过一键启动就弹窗
        if (started)
        {
            var result = MessageBox.Show(this,
                "服务端正在运行，是否同时关闭所有服务端进程？\n\n是 = 关闭服务端并退出\n否 = 保留服务端运行，仅退出控制台\n取消 = 不退出",
                "关闭确认",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);

            if (result == DialogResult.Cancel)
            {
                e.Cancel = true;
                return;
            }

            if (result == DialogResult.Yes)
            {
                stopping = true;
                monitorTimer?.Stop();
                for (int i = 0; i < 7; i++)
                {
                    try
                    {
                        if (processes[i] != null && !processes[i].HasExited)
                        {
                            processes[i].Kill();
                        }
                    }
                    catch { }
                }
            }
            // 选"否"的话，直接退出控制台，不杀进程
        }

        base.OnFormClosing(e);
    }

    private void AppendStatus(string msg)
    {
        statusLabel.Text = msg;
    }

    private void LoadConfig()
    {
        try
        {
            string cfgPath = Path.Combine(Application.StartupPath, "config.ini");
            if (File.Exists(cfgPath))
            {
                string[] lines = File.ReadAllLines(cfgPath);
                foreach (string line in lines)
                {
                    if (line.StartsWith("GameName=")) gameName = line.Substring(9);
                    else if (line.StartsWith("LoginPort=")) loginPort = int.Parse(line.Substring(10));
                    else if (line.StartsWith("GatePort=")) gatePort = int.Parse(line.Substring(9));
                    else if (line.StartsWith("InnerIP=")) innerIP = line.Substring(8);
                    else if (line.StartsWith("OuterIP=")) outerIP = line.Substring(8);
                    else if (line.StartsWith("RestartTime=")) restartTime = line.Substring(12);
                    else
                    {
                        // 进程路径：Process0=xxx, Process1=xxx ...
                        for (int i = 0; i < 7; i++)
                        {
                            string prefix = $"Process{i}=";
                            if (line.StartsWith(prefix))
                                processFiles[i] = line.Substring(prefix.Length);
                        }
                    }
                }
            }
        }
        catch { }
    }

    private void SaveConfig()
    {
        try
        {
            string cfgPath = Path.Combine(Application.StartupPath, "config.ini");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"GameName={gameName}");
            sb.AppendLine($"LoginPort={loginPort}");
            sb.AppendLine($"GatePort={gatePort}");
            sb.AppendLine($"InnerIP={innerIP}");
            sb.AppendLine($"OuterIP={outerIP}");
            sb.AppendLine($"RestartTime={restartTime}");
            for (int i = 0; i < 7; i++)
            {
                sb.AppendLine($"Process{i}={processFiles[i]}");
            }
            File.WriteAllText(cfgPath, sb.ToString());
        }
        catch { }
    }
}
