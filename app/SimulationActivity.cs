using System;
using System.IO;
using System.Text;
using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.Opengl;
using Android.OS;
using Android.Systems;
using Android.Views;
using Android.Widget;
using Java.Lang;
using Javax.Microedition.Khronos.Egl;
using Javax.Microedition.Khronos.Opengles;

namespace OpenBveAndroid
{
    [Activity(
        Label = "OpenBVE Simulation",
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
    public class SimulationActivity : Activity
    {
        private string routePath = "";
        private string trainPath = "";
        private int viewDistance = 600;
        private bool enableMouseMascon = true;
        private int mouseSensi = 2;
        private int codePage = 932;

        private MasconOverlayView? masconOverlay;
        private GLSurfaceView? glView;
        private LinearLayout? loadingOverlay;
        private ProgressBar? loadingSpinner;
        private TextView? txtLoadingStatus;
        private Button? btnLoadingBack;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            Window?.AddFlags(WindowManagerFlags.Fullscreen | WindowManagerFlags.KeepScreenOn);

            routePath = Intent?.GetStringExtra("ROUTE_PATH") ?? "";
            trainPath = Intent?.GetStringExtra("TRAIN_PATH") ?? "";
            viewDistance = Intent?.GetIntExtra("VIEW_DIST", 600) ?? 600;
            string glShrink = Intent?.GetStringExtra("GL_SHRINK") ?? "2";
            string glVsync = Intent?.GetStringExtra("GL_VSYNC") ?? "1";
            enableMouseMascon = Intent?.GetBooleanExtra("MOUSE_MASCON", true) ?? true;
            mouseSensi = Intent?.GetIntExtra("MOUSE_SENSI", 2) ?? 2;
            bool showTouchOverlay = Intent?.GetBooleanExtra("TOUCH_OVERLAY", true) ?? true;
            codePage = Intent?.GetIntExtra("CODEPAGE", 932) ?? 932;

            Os.Setenv("LIBGL_BATCH", "1", true);
            Os.Setenv("LIBGL_SHRINK", glShrink, true);
            Os.Setenv("LIBGL_VSYNC", glVsync, true);

            JavaSystem.LoadLibrary("openal");
            JavaSystem.LoadLibrary("SDL2");
            JavaSystem.LoadLibrary("GL");

            var rootContainer = new FrameLayout(this);

            glView = new GLSurfaceView(this);
            glView.SetEGLContextClientVersion(2);
            glView.SetRenderer(new OpenBveGlRenderer(this, routePath, trainPath, viewDistance, Encoding.GetEncoding(codePage)));
            rootContainer.AddView(glView);

            if (showTouchOverlay)
            {
                masconOverlay = new MasconOverlayView(this);
                masconOverlay.OnMasconStep += (key, count) =>
                {
                    for (int i = 0; i < count; i++)
                        DispatchOpenBveKey(key);
                };
                masconOverlay.OnVirtualKeyPress += key =>
                {
                    if (key == "Escape")
                        Finish();
                    else
                        DispatchOpenBveKey(key);
                };
                rootContainer.AddView(masconOverlay);
            }

            loadingOverlay = BuildLoadingOverlay();
            rootContainer.AddView(loadingOverlay);

            SetContentView(rootContainer);
        }

        private LinearLayout BuildLoadingOverlay()
        {
            var layout = new LinearLayout(this)
            {
                Orientation = Orientation.Vertical
            };
            layout.SetGravity(GravityFlags.Center);
            layout.SetBackgroundColor(Color.ParseColor("#F010141C"));
            layout.SetPadding(48, 32, 48, 32);

            loadingSpinner = new ProgressBar(this)
            {
                Indeterminate = true
            };
            layout.AddView(loadingSpinner);

            var title = new TextView(this)
            {
                Text = "Memuat Simulasi OpenBVE",
                TextSize = 18f,
                Gravity = GravityFlags.Center
            };
            title.SetTextColor(Color.White);
            title.SetTypeface(null, TypefaceStyle.Bold);
            title.SetPadding(0, 20, 0, 8);
            layout.AddView(title);

            string rName = System.IO.Path.GetFileName(routePath);
            string tName = System.IO.Path.GetFileName(trainPath);
            var detail = new TextView(this)
            {
                Text = $"Rute: {rName}\nKereta: {tName}",
                TextSize = 13f,
                Gravity = GravityFlags.Center
            };
            detail.SetTextColor(Color.ParseColor("#94A3B8"));
            detail.SetPadding(0, 0, 0, 16);
            layout.AddView(detail);

            txtLoadingStatus = new TextView(this)
            {
                Text = "Menyiapkan layar OpenGL & GL4ES...",
                TextSize = 14f,
                Gravity = GravityFlags.Center
            };
            txtLoadingStatus.SetTextColor(Color.ParseColor("#38BDF8"));
            layout.AddView(txtLoadingStatus);

            btnLoadingBack = new Button(this)
            {
                Text = "Kembali ke Menu",
                Visibility = ViewStates.Gone
            };
            btnLoadingBack.Click += (_, _) => Finish();
            var btnParams = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WrapContent,
                ViewGroup.LayoutParams.WrapContent);
            btnParams.TopMargin = 24;
            layout.AddView(btnLoadingBack, btnParams);

            return layout;
        }

        public void UpdateLoadingStatus(string status, bool isError = false)
        {
            CrashLogger.Log("STATUS: " + status);
            RunOnUiThread(() =>
            {
                if (txtLoadingStatus != null)
                {
                    txtLoadingStatus.Text = status;
                    txtLoadingStatus.SetTextColor(isError
                        ? Color.ParseColor("#F87171")
                        : Color.ParseColor("#38BDF8"));
                }
                if (isError)
                {
                    if (loadingSpinner != null) loadingSpinner.Visibility = ViewStates.Gone;
                    if (btnLoadingBack != null) btnLoadingBack.Visibility = ViewStates.Visible;
                }
            });
        }

        public void HideLoadingOverlay()
        {
            CrashLogger.Log("Loading finished, showing simulation");
            RunOnUiThread(() =>
            {
                if (loadingOverlay != null)
                    loadingOverlay.Visibility = ViewStates.Gone;
            });
        }

        public string EnsureDataExtracted()
        {
            string baseExt = GetExternalFilesDir(null)?.AbsolutePath ?? FilesDir!.AbsolutePath;
            string dataDest = System.IO.Path.Combine(baseExt, "Data");
            string marker = System.IO.Path.Combine(dataDest, ".extracted_v2");
            if (!File.Exists(marker))
            {
                Directory.CreateDirectory(dataDest);
                CopyAssetFolder("Data", dataDest);
                File.WriteAllText(marker, "ok");
            }
            return dataDest;
        }

        private void CopyAssetFolder(string assetPath, string destPath)
        {
            string[]? items = null;
            try { items = Assets?.List(assetPath); } catch { }

            if (items != null && items.Length > 0)
            {
                Directory.CreateDirectory(destPath);
                foreach (string item in items)
                {
                    string childAsset = string.IsNullOrEmpty(assetPath) ? item : $"{assetPath}/{item}";
                    CopyAssetFolder(childAsset, System.IO.Path.Combine(destPath, item));
                }
            }
            else
            {
                try
                {
                    using var src = Assets!.Open(assetPath);
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destPath)!);
                    using var dst = File.Create(destPath);
                    src.CopyTo(dst);
                }
                catch
                {
                    Directory.CreateDirectory(destPath);
                }
            }
        }

        public override bool OnGenericMotionEvent(MotionEvent? e)
        {
            if (enableMouseMascon && e != null &&
                e.Action == MotionEventActions.Scroll &&
                e.IsFromSource(InputSourceType.Mouse))
            {
                float vScroll = e.GetAxisValue(Axis.Vscroll);
                if (vScroll != 0f)
                {
                    int direction = vScroll < 0 ? 1 : -1;
                    int totalSteps = direction * mouseSensi;
                    string key = totalSteps > 0 ? "z" : "a";
                    int count = System.Math.Abs(totalSteps);

                    for (int i = 0; i < count; i++)
                        DispatchOpenBveKey(key);

                    masconOverlay?.SyncNotchFromMouseWheel(totalSteps);
                    return true;
                }
            }
            return base.OnGenericMotionEvent(e);
        }

        private void DispatchOpenBveKey(string keyName)
        {
            OpenBveEngineBridge.HandleKey(keyName);
        }

        protected override void OnPause()
        {
            base.OnPause();
            glView?.OnPause();
        }

        protected override void OnResume()
        {
            base.OnResume();
            glView?.OnResume();
        }

        private class OpenBveGlRenderer : Java.Lang.Object, GLSurfaceView.IRenderer
        {
            private readonly SimulationActivity activity;
            private readonly string route;
            private readonly string train;
            private readonly int dist;
            private readonly Encoding enc;
            private bool initialized;
            private int surfaceW = 1280;
            private int surfaceH = 720;
            private long lastTickMs;

            public OpenBveGlRenderer(SimulationActivity act, string routePath, string trainPath, int viewDist, Encoding encoding)
            {
                activity = act;
                route = routePath;
                train = trainPath;
                dist = viewDist;
                enc = encoding;
            }

            public void OnSurfaceCreated(IGL10? gl, Javax.Microedition.Khronos.Egl.EGLConfig? config)
            {
                if (initialized) return;
                initialized = true;
                lastTickMs = SystemClock.ElapsedRealtime();

                try
                {
                    activity.UpdateLoadingStatus("1/4 Mengekstrak aset Data OpenBVE...");
                    string dataFolder = activity.EnsureDataExtracted();

                    activity.UpdateLoadingStatus("2/4 Mengikat OpenTK ke GL4ES (Mali)...");
                    OpenBveEngineBridge.InitOpenGlContext();

                    activity.UpdateLoadingStatus("3/4 Memuat plugin, rute & kereta...");
                    OpenBveEngineBridge.LoadRouteAndTrain(dataFolder, route, train, dist, enc, msg =>
                    {
                        activity.UpdateLoadingStatus(msg);
                    });

                    OpenBveEngineBridge.Resize(surfaceW, surfaceH);
                    activity.HideLoadingOverlay();
                }
                catch (System.Exception ex)
                {
                    string extra = ex is System.TypeLoadException tle ? $" [TypeName={tle.TypeName}]" : "";
                    CrashLogger.Log("LOAD_FAIL" + extra + ": " + ex);
                    activity.UpdateLoadingStatus("Gagal memuat simulasi:\n" + ex.Message + extra, true);
                }
            }

            public void OnSurfaceChanged(IGL10? gl, int width, int height)
            {
                surfaceW = System.Math.Max(1, width);
                surfaceH = System.Math.Max(1, height);
                GLES20.GlViewport(0, 0, surfaceW, surfaceH);
                OpenBveEngineBridge.Resize(surfaceW, surfaceH);
            }

            public void OnDrawFrame(IGL10? gl)
            {
                long now = SystemClock.ElapsedRealtime();
                double dt = System.Math.Clamp((now - lastTickMs) / 1000.0, 0.001, 0.1);
                lastTickMs = now;

                if (!OpenBveEngineBridge.IsReady)
                {
                    GLES20.GlClearColor(0.06f, 0.08f, 0.11f, 1.0f);
                    GLES20.GlClear(GLES20.GlColorBufferBit | GLES20.GlDepthBufferBit);
                    return;
                }

                OpenBveEngineBridge.RenderFrame(dt);
            }
        }
    }
}
