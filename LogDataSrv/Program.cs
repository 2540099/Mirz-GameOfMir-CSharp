using System;
using System.Threading;
using LogDataSrv;

internal static class Program
{
    private static int Main()
    {
        // 不改 Console.OutputEncoding：Windows 的 cmd 输出码页是 936，
        // 强行设成 UTF-8 反而会显示成乱码；Linux 的控制台本来就是 UTF-8。
        var service = new LogDataService();

        using var stop = new ManualResetEventSlim(false);
        Console.CancelKeyPress += (s, e) => { e.Cancel = true; stop.Set(); };
        AppDomain.CurrentDomain.ProcessExit += (s, e) => stop.Set();

        try
        {
            service.Start();
        }
        catch (Exception ex)
        {
            Console.WriteLine("启动失败: " + ex.Message);
            return 1;
        }

        stop.Wait();
        service.Stop();
        return 0;
    }
}
