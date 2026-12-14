#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.Opengl;
using Android.OS;
using Android.Views;
using Android.Widget;
using Javax.Microedition.Khronos.Opengles;

namespace OpenBveAndroid
{
    using Activity = global::Android.App.Activity;
    using Path = System.IO.Path;

    [Activity(
        Label = "OpenBVE Simulation",
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden,
        Theme = "@android:style/Theme.NoTitleBar.Fullscreen")]
    public class SimulationActivity : Activity, GLSurfaceView.IRenderer
    {
        [DllImport("libc", CallingConvention = CallingConvention.Cdecl)]
        private static extern int setenv(string name, string value, int overwrite);

        static SimulationActivity()
        {
            try
            {
                setenv("LIBGL_ES", "2", 1);
                setenv("LIBGL_GL", "21", 1);
                setenv("LIBGL_FB", "2", 1);
                setenv("LIBGL_NPOT", "3", 1);
                setenv("LIBGL_SHRINK", "0", 1);
                setenv("LIBGL_AVOID16BITS", "1", 1);
                setenv("LIBGL_NOERROR", "1", 1);
                setenv("LIBGL_BATCH", "1", 1);
            }
            catch (Exception ex)
            {
                CrashLogger.Log("Setenv LIBGL warning: " + ex.Message);
            }
        }

        private GLSurfaceView _glView = null!;
        private MasconOverlayView _hudView = null!;
        private TextView _loadingBanner = null!;
        private string _routePath = "";
        private string _trainPath = "";
        private int _viewDist = 600;
        private bool _loadStarted;
        private readonly Stopwatch _frameWatch = Stopwatch.StartNew();

        private float _lastTouchX;
        private float _lastTouchY;
        private bool _isDraggingCamera;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            OpenBveEngineBridge.ResetSession();
            CrashLogger.Log("=== SimulationActivity OnCreate ===");

            try
            {
                RequestWindowFeature(WindowFeatures.NoTitle);
            }
            catch { }

            _routePath = Intent?.GetStringExtra("ROUTE_PATH") ?? "";
            _trainPath = Intent?.GetStringExtra("TRAIN_PATH") ?? "";
            _viewDist = Intent?.GetIntExtra("VIEW_DIST", 600) ?? 600;

            var root = new FrameLayout(this);
            root.SetBackgroundColor(Color.Black);

            _glView = new GLSurfaceView(this);
            _glView.SetEGLContextClientVersion(2);
            _glView.PreserveEGLContextOnPause = true;
            _glView.SetRenderer(this);
            _glView.RenderMode = Rendermode.Continuously;
            OpenBveEngineBridge.SetGlEventPoster(act => _glView?.QueueEvent(act));

            var glParams = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent,
                GravityFlags.Center);
            root.AddView(_glView, glParams);

            _hudView = new MasconOverlayView(this);
            root.AddView(_hudView, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent));

            _loadingBanner = new TextView(this)
            {
                Text = "STATUS: 1/4 Menyiapkan OpenGL ES / GL4ES...",
                TextSize = 15f,
                Gravity = GravityFlags.Center
            };
            _loadingBanner.SetTextColor(Color.White);
            _loadingBanner.SetBackgroundColor(Color.Argb(220, 15, 23, 42));
            _loadingBanner.SetPadding(28, 24, 28, 24);
            root.AddView(_loadingBanner, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.WrapContent,
                GravityFlags.Center));

            SetContentView(root);
            EnterImmersiveFullscreen();
            CrashLogger.Log("=== SimulationActivity ContentView Ready ===");
        }

        public override void OnWindowFocusChanged(bool hasFocus)
        {
            base.OnWindowFocusChanged(hasFocus);
            if (hasFocus)
                EnterImmersiveFullscreen();
        }

        public void OnSurfaceCreated(IGL10? gl, Javax.Microedition.Khronos.Egl.EGLConfig? config)
        {
            CrashLogger.Log("GLSurfaceView.OnSurfaceCreated");
            try
            {
                OpenBveEngineBridge.InitOpenGlContext();
            }
            catch (Exception ex)
            {
                CrashLogger.Log("InitOpenGlContext error: " + ex);
                UpdateStatus("GAGAL INIT OPENGL: " + ex.Message);
                return;
            }

            if (_loadStarted) return;
            _loadStarted = true;

            string dataFolder = Path.Combine(GetExternalFilesDir(null)?.AbsolutePath ?? FilesDir!.AbsolutePath, "Data");
            Task.Run(() =>
            {
                try
                {
                    UpdateStatus("STATUS: 2/4 Mengekstrak aset Data OpenBVE...");
                    OpenBveEngineBridge.LoadRouteAndTrain(
                        dataFolder,
                        _routePath,
                        _trainPath,
                        _viewDist,
                        Encoding.UTF8,
                        msg => UpdateStatus("STATUS: " + msg));

                    RunOnUiThread(() =>
                    {
                        _loadingBanner.Visibility = ViewStates.Gone;
                    });
                }
                catch (Exception ex)
                {
                    CrashLogger.Log("Simulation load failed: " + ex);
                    string stackSnippet = "";
                    if (!string.IsNullOrWhiteSpace(ex.StackTrace))
                    {
                        var stLines = ex.StackTrace.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        int take = Math.Min(4, stLines.Length);
                        stackSnippet = "\n\n" + string.Join("\n", stLines, 0, take);
                    }
                    string hostErr = !string.IsNullOrWhiteSpace(OpenBveEngineBridge.LastHostError)
                        ? "\nHost: " + OpenBveEngineBridge.LastHostError
                        : "";
                    string detailMsg = $"{ex.GetType().Name}: {ex.Message}{hostErr}{stackSnippet}";
                    RunOnUiThread(() =>
                    {
                        _loadingBanner.Text = "GAGAL MEMUAT RUTE:\n" + ex.Message;
                        new AlertDialog.Builder(this)
                            .SetTitle("Gagal Memuat Simulasi")
                            .SetMessage(detailMsg + "\n\nDetail lengkap ada di Download/openbve_trace.txt")
                            .SetPositiveButton("Kembali", (_, _) => Finish())
                            .Show();
                    });
                }
            });
        }

        public void OnSurfaceChanged(IGL10? gl, int width, int height)
        {
            CrashLogger.Log($"GLSurfaceView.OnSurfaceChanged -> {width}x{height}");
            OpenBveEngineBridge.Resize(width, height);
        }

        public void OnDrawFrame(IGL10? gl)
        {
            double dt = _frameWatch.Elapsed.TotalSeconds;
            _frameWatch.Restart();
            if (dt <= 0.0 || dt > 0.1) dt = 0.016;

            OpenBveEngineBridge.RenderFrame(dt);
        }

        public override bool OnTouchEvent(MotionEvent? e)
        {
            if (e == null) return base.OnTouchEvent(e);
            switch (e.ActionMasked)
            {
                case MotionEventActions.Down:
                    _lastTouchX = e.GetX();
                    _lastTouchY = e.GetY();
                    _isDraggingCamera = true;
                    return true;

                case MotionEventActions.Move:
                    if (_isDraggingCamera)
                    {
                        float dx = e.GetX() - _lastTouchX;
                        float dy = e.GetY() - _lastTouchY;
                        _lastTouchX = e.GetX();
                        _lastTouchY = e.GetY();
                        OpenBveEngineBridge.RotateCameraLook(dx * 0.004, dy * 0.004);
                        return true;
                    }
                    break;

                case MotionEventActions.Up:
                case MotionEventActions.Cancel:
                    _isDraggingCamera = false;
                    break;
            }
            return base.OnTouchEvent(e);
        }

        private void UpdateStatus(string text)
        {
            CrashLogger.Log(text);
            RunOnUiThread(() =>
            {
                if (_loadingBanner != null)
                    _loadingBanner.Text = text;
            });
        }

        private void EnterImmersiveFullscreen()
        {
            try
            {
                var win = Window;
                if (win == null) return;
                win.AddFlags(WindowManagerFlags.Fullscreen | WindowManagerFlags.KeepScreenOn);

                if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
                {
                    if (win.DecorView != null)
                    {
                        win.SetDecorFitsSystemWindows(false);
                        var ctrl = win.InsetsController;
                        if (ctrl != null)
                        {
                            ctrl.Hide(WindowInsets.Type.StatusBars() | WindowInsets.Type.NavigationBars());
                            ctrl.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
                        }
                    }
                }
                else if (win.DecorView != null)
                {
#pragma warning disable CS0618
                    win.DecorView.SystemUiVisibility = (StatusBarVisibility)(
                        SystemUiFlags.ImmersiveSticky |
                        SystemUiFlags.Fullscreen |
                        SystemUiFlags.HideNavigation |
                        SystemUiFlags.LayoutFullscreen |
                        SystemUiFlags.LayoutHideNavigation |
                        SystemUiFlags.LayoutStable);
#pragma warning restore CS0618
                }
            }
            catch (Exception ex)
            {
                CrashLogger.Log("EnterImmersiveFullscreen warning: " + ex.Message);
            }
        }

        protected override void OnResume()
        {
            base.OnResume();
            EnterImmersiveFullscreen();
            _glView?.OnResume();
        }

        protected override void OnPause()
        {
            _glView?.OnPause();
            base.OnPause();
        }

        protected override void OnDestroy()
        {
            OpenBveEngineBridge.SetGlEventPoster(null);
            OpenBveEngineBridge.ResetSession();
            base.OnDestroy();
        }
    }
}
