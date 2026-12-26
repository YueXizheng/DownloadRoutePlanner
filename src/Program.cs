using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DownloadRoutePlanner
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string reportPath = null;
            string dataDir = null;
            string previewDir = null;
            string aiProbePath = null;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i] ?? "";
                if (arg == "--self-test")
                {
                    reportPath = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i].Trim('"') : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "self-test.txt");
                }
                else if (arg.StartsWith("--self-test="))
                {
                    reportPath = arg.Substring("--self-test=".Length).Trim('"');
                }
                else if (arg == "--data-dir" && i + 1 < args.Length)
                {
                    dataDir = args[++i].Trim('"');
                }
                else if (arg.StartsWith("--data-dir="))
                {
                    dataDir = arg.Substring("--data-dir=".Length).Trim('"');
                }
                else if (arg == "--ui-preview" && i + 1 < args.Length)
                {
                    previewDir = args[++i].Trim('"');
                }
                else if (arg.StartsWith("--ui-preview="))
                {
                    previewDir = arg.Substring("--ui-preview=".Length).Trim('"');
                }
                else if (arg == "--ai-probe")
                {
                    aiProbePath = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i].Trim('"') : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ai-probe.txt");
                }
                else if (arg.StartsWith("--ai-probe="))
                {
                    aiProbePath = arg.Substring("--ai-probe=".Length).Trim('"');
                }
            }
            if (!String.IsNullOrEmpty(reportPath))
            {
                return SelfTest.Run(reportPath);
            }
            if (!String.IsNullOrEmpty(aiProbePath))
            {
                return AiRouteAdvisor.RunLiveProbe(aiProbePath);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!String.IsNullOrEmpty(previewDir))
            {
                return UiPreview.Run(previewDir);
            }
            try
            {
                bool createdNew;
                using (Mutex singleInstance = new Mutex(true, "Local\\DownloadRoutePlanner.SingleInstance", out createdNew))
                {
                    if (!createdNew)
                    {
                        MessageBox.Show("下载路线规划已经打开了，请在桌面或任务栏找到它的窗口。", "下载路线规划", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return 0;
                    }
                    try
                    {
                        RoadmapStore store = new RoadmapStore(String.IsNullOrWhiteSpace(dataDir) ? RoadmapStore.DefaultDataDirectory() : dataDir);
                        store.Load();
                        Application.Run(new MainForm(store));
                        return 0;
                    }
                    finally
                    {
                        try { singleInstance.ReleaseMutex(); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                try
                {
                    ConfirmDialog.Info(null, "下载路线规划遇到问题", "应用遇到了一个意外问题：\n" + ex.Message + "\n\n请重新打开应用；你的路线图文件不会被删除。");
                }
                catch
                {
                    MessageBox.Show(ex.Message, "下载路线规划", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }
    }
}
