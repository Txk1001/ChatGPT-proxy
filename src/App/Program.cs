using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using ChatGptProxy.Core;

namespace ChatGptProxy.App
{
    internal static class Program
    {
        private const string MutexName = @"Local\ChatGPTProxy_SingleInstance_Mutex";
        private const string ShowEventName = @"Local\ChatGPTProxy_ShowEvent";
        private const string LaunchEventName = @"Local\ChatGPTProxy_LaunchEvent";

        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | SecurityProtocolType.Tls12;

            bool autoLaunch = false;
            bool startMinimized = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = (args[i] ?? "").Trim().ToLowerInvariant();
                    if (arg == "--launch")
                    {
                        autoLaunch = true;
                    }
                    else if (arg == "--minimized" || arg == "--tray")
                    {
                        startMinimized = true;
                    }
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SignalExistingInstance(autoLaunch);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    if (e != null && e.Exception != null)
                    {
                        AppLogger.Error("GUI", "UI 线程未处理异常: " + e.Exception.Message);
                    }
                };

                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e != null ? (e.ExceptionObject as Exception) : null;
                    if (ex != null)
                    {
                        AppLogger.Error("GUI", "应用域未处理异常: " + ex.Message);
                    }
                    try { TempSystemProxyGuard.RestoreIfBackedUp(); } catch (Exception) { }
                };

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                using (EventWaitHandle launchEvent = new EventWaitHandle(false, EventResetMode.AutoReset, LaunchEventName))
                using (ManualResetEvent shutdownEvent = new ManualResetEvent(false))
                using (MainForm form = new MainForm(autoLaunch, startMinimized))
                {
                    Thread wakeThread = new Thread(delegate()
                    {
                        WaitHandle[] handles = new WaitHandle[] { shutdownEvent, showEvent, launchEvent };
                        while (true)
                        {
                            int index = WaitHandle.WaitAny(handles);
                            if (index == 0)
                            {
                                break;
                            }
                            else if (index == 1)
                            {
                                if (!form.IsDisposed && form.IsHandleCreated)
                                {
                                    try
                                    {
                                        form.BeginInvoke(new MethodInvoker(delegate { form.RestoreFromTray(); }));
                                    }
                                    catch (Exception)
                                    {
                                    }
                                }
                            }
                            else if (index == 2)
                            {
                                form.TriggerLaunchFromExternalWakeup();
                            }
                        }
                    });
                    wakeThread.IsBackground = true;
                    wakeThread.Name = "SingleInstanceWakeup";
                    wakeThread.Start();

                    Application.Run(form);

                    shutdownEvent.Set();
                    try { wakeThread.Join(500); } catch (Exception) { }
                }
            }
        }

        private static void SignalExistingInstance(bool launchRequested)
        {
            string eventName = launchRequested ? LaunchEventName : ShowEventName;
            try
            {
                using (EventWaitHandle handle = EventWaitHandle.OpenExisting(eventName))
                {
                    handle.Set();
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
