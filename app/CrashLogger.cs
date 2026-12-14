#nullable enable
using System;
using System.IO;
using Android.App;

namespace OpenBveAndroid
{
    internal sealed class JavaUncaughtHandler : Java.Lang.Object, Java.Lang.Thread.IUncaughtExceptionHandler
    {
        public void UncaughtException(Java.Lang.Thread t, Java.Lang.Throwable e)
        {
            CrashLogger.Log("JAVA_UNCAUGHT: " + e);
        }
    }

    public static class CrashLogger
    {
        private static readonly object SyncLock = new();
        private static bool _initialized;

        public static string TraceFilePath => "/storage/emulated/0/Download/openbve_trace.txt";

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
                Java.Lang.Thread.DefaultUncaughtExceptionHandler = new JavaUncaughtHandler();
                AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                    Log("UNHANDLED_DOTNET: " + (e.ExceptionObject?.ToString() ?? "null"));
                Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
                    Log("UNHANDLED_ANDROID: " + (e.Exception?.ToString() ?? "null"));
            }
            catch { }
        }

        public static void Clear()
        {
            lock (SyncLock)
            {
                try { if (File.Exists(TraceFilePath)) File.Delete(TraceFilePath); } catch { }
                try
                {
                    var extDir = Application.Context?.GetExternalFilesDir(null)?.AbsolutePath;
                    if (!string.IsNullOrEmpty(extDir))
                    {
                        var f = Path.Combine(extDir, "openbve_trace.txt");
                        if (File.Exists(f)) File.Delete(f);
                    }
                }
                catch { }
            }
        }

        public static void Log(string message)
        {
            Init();
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}\n";
            Android.Util.Log.Info("OpenBVE", message);

            lock (SyncLock)
            {
                try
                {
                    var extDir = Application.Context?.GetExternalFilesDir(null)?.AbsolutePath;
                    if (!string.IsNullOrEmpty(extDir))
                    {
                        Directory.CreateDirectory(extDir);
                        File.AppendAllText(Path.Combine(extDir, "openbve_trace.txt"), line);
                    }
                }
                catch { }

                try
                {
                    File.AppendAllText(TraceFilePath, line);
                }
                catch { }
            }
        }

        public static string ReadTail(int maxChars = 6000)
        {
            try
            {
                string path = File.Exists(TraceFilePath)
                    ? TraceFilePath
                    : Path.Combine(Application.Context?.GetExternalFilesDir(null)?.AbsolutePath ?? "", "openbve_trace.txt");

                if (!File.Exists(path)) return "Belum ada log trace.";
                string txt = File.ReadAllText(path);
                return txt.Length <= maxChars ? txt : txt.Substring(txt.Length - maxChars);
            }
            catch (Exception ex)
            {
                return "Gagal membaca log: " + ex.Message;
            }
        }
    }
}
