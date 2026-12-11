using System;
using System.Text;
using Android.App;
using Android.Content.PM;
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
            glView.SetRenderer(new OpenBveGlRenderer(routePath, trainPath, viewDistance, Encoding.GetEncoding(codePage)));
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

            SetContentView(rootContainer);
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
            private readonly string route;
            private readonly string train;
            private readonly int dist;
            private readonly Encoding enc;

            public OpenBveGlRenderer(string routePath, string trainPath, int viewDist, Encoding encoding)
            {
                route = routePath;
                train = trainPath;
                dist = viewDist;
                enc = encoding;
            }

            public void OnSurfaceCreated(IGL10? gl, EGLConfig? config)
            {
            }

            public void OnSurfaceChanged(IGL10? gl, int width, int height)
            {
                GLES20.GlViewport(0, 0, width, height);
            }

            public void OnDrawFrame(IGL10? gl)
            {
            }
        }
    }
}
