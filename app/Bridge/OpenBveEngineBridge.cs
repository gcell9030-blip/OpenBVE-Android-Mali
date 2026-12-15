#nullable enable
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Android.Opengl;
using LibRender2;
using LibRender2.Viewports;
using OpenBveApi;
using OpenBveApi.FileSystem;
using OpenBveApi.Hosts;
using OpenBveApi.Math;
using OpenBveApi.Objects;
using OpenBveApi.Routes;
using OpenBveApi.Sounds;
using OpenBveApi.Textures;
using OpenTK;
using OpenTK.Graphics;
using OpenTK.Graphics.OpenGL;
using OpenTK.Platform;
using RouteManager2;

namespace OpenBveAndroid
{
    using Path = System.IO.Path;
    using Vector3 = global::OpenBveApi.Math.Vector3;
    public struct HudTelemetry
    {
        public double SpeedKmh;
        public double TrackPositionMeters;
        public string ReverserLabel;
        public string NotchLabel;
        public string CameraLabel;
        public double Fps;
    }

    public static partial class OpenBveEngineBridge
    {
        public static bool IsReady { get; private set; }
        public static string? LastHostError;

        private static bool _loggedFirstFrame;
        private static bool _loggedFirstDrawTick;
        private static Action<Action>? _glEventPoster;
        private static IGraphicsContext? _glContext;

        public static void SetGlEventPoster(Action<Action>? poster)
        {
            _glEventPoster = poster;
        }
        private static IntPtr _libGlHandle;
        private static IntPtr _libEglHandle;

        private static AndroidHost? _host;
        private static AndroidOptions? _options;
        private static AndroidRenderer? _renderer;
        private static CurrentRoute? _currentRoute;

        private static readonly ConcurrentQueue<Action> GlQueue = new();
        private static readonly List<TextureInterface> TexPlugins = new();
        private static readonly List<ObjectInterface> ObjPlugins = new();
        private static readonly List<SoundInterface> SndPlugins = new();
        private static readonly List<RouteInterface> RoutePlugins = new();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr GetProcAddrDel(string name);
        private static GetProcAddrDel? _gl4esGetProc;
        private static GetProcAddrDel? _eglGetProc;
        private static int _glThreadId = -1;

        private static int _reverser = 0;     // -1 = R, 0 = N, 1 = F
        private static int _powerNotch = 0;   // 0..4
        private static int _brakeNotch = 4;   // 0..8 (9 = EB)
        private static double _speedMps = 0.0;
        private static double _trackPos = 0.0;
        private static int _cameraMode = 0;   // 0 = Cab, 1 = Exterior, 2 = Free
        private static double _lookYaw = 0.0;
        private static double _lookPitch = 0.0;
        private static double _fpsSmoothed = 60.0;

        static OpenBveEngineBridge()
        {
            try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); } catch { }
        }

        public static void CycleReverser()
        {
            if (_speedMps > 0.2) return;
            _reverser = _reverser == 0 ? 1 : (_reverser == 1 ? -1 : 0);
        }

        public static void ChangePower(int delta)
        {
            if (delta > 0 && _brakeNotch > 0)
            {
                _brakeNotch = Math.Max(0, _brakeNotch - 1);
                return;
            }
            _powerNotch = Math.Clamp(_powerNotch + delta, 0, 4);
        }

        public static void ChangeBrake(int delta)
        {
            if (delta > 0 && _powerNotch > 0)
                _powerNotch = 0;
            _brakeNotch = Math.Clamp(_brakeNotch + delta, 0, 9);
        }

        public static void ApplyEmergencyBrake()
        {
            _powerNotch = 0;
            _brakeNotch = 9;
        }

        public static void TriggerHorn()
        {
            CrashLogger.Log("Horn triggered");
        }

        public static void CycleCameraMode()
        {
            _cameraMode = (_cameraMode + 1) % 3;
            _lookYaw = 0.0;
            _lookPitch = 0.0;
        }

        public static void RotateCameraLook(double dYaw, double dPitch)
        {
            _lookYaw = Math.Clamp(_lookYaw + dYaw, -2.5, 2.5);
            _lookPitch = Math.Clamp(_lookPitch + dPitch, -1.2, 1.2);
        }

        public static void ResetCameraLook()
        {
            _lookYaw = 0.0;
            _lookPitch = 0.0;
        }

        public static HudTelemetry GetHudState()
        {
            string rev = _reverser == 1 ? "F" : (_reverser == -1 ? "R" : "N");
            string notch = _brakeNotch == 9 ? "EB"
                : (_brakeNotch > 0 ? $"B{_brakeNotch}"
                : (_powerNotch > 0 ? $"P{_powerNotch}" : "N"));
            string cam = _cameraMode == 0 ? "CAB" : (_cameraMode == 1 ? "EXT" : "FREE");

            return new HudTelemetry
            {
                SpeedKmh = Math.Abs(_speedMps) * 3.6,
                TrackPositionMeters = _trackPos,
                ReverserLabel = rev,
                NotchLabel = notch,
                CameraLabel = cam,
                Fps = _fpsSmoothed
            };
        }

        public static void ProcessGlQueue()
        {
            _glThreadId = Environment.CurrentManagedThreadId;
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 12 && GlQueue.TryDequeue(out var act))
            {
                try { act(); }
                catch (Exception ex) { CrashLogger.Log("GLQueue error: " + ex.Message); }
            }
        }

        public static void ResetSession()
        {
            IsReady = false;
            _loggedFirstFrame = false;
            _loggedFirstDrawTick = false;
            _glContext = null;
            _glThreadId = -1;
            _renderer = null;
            _currentRoute = null;
            _lastVisUpdatePos = double.NaN;
            while (GlQueue.TryDequeue(out _)) { }
        }

        private static void RunOnGlThread(Action action)
        {
            if (_glThreadId != -1 && Environment.CurrentManagedThreadId == _glThreadId)
            {
                action();
                return;
            }

            using var done = new ManualResetEventSlim(false);
            Exception? caught = null;
            int executed = 0;

            Action runner = () =>
            {
                if (Interlocked.Exchange(ref executed, 1) != 0) return;
                _glThreadId = Environment.CurrentManagedThreadId;
                CrashLogger.Log($"RunOnGlThread: executing on GLThread (tid={_glThreadId})...");
                try { action(); }
                catch (Exception ex) { caught = ex; }
                finally
                {
                    CrashLogger.Log("RunOnGlThread: action finished on GLThread.");
                    done.Set();
                }
            };

            GlQueue.Enqueue(runner);
            try { _glEventPoster?.Invoke(runner); } catch { }

            if (!done.Wait(TimeSpan.FromSeconds(30)))
                throw new TimeoutException($"GLThread timeout menunggu antrean OpenGL (30 detik, drawTick={_loggedFirstDrawTick}, ran={executed}).");
            if (caught != null) throw caught;
        }

        public static void InitOpenGlContext()
        {
            if (_glContext != null) return;

            NativeLibrary.TryLoad("libGL.so", out _libGlHandle);
            NativeLibrary.TryLoad("libEGL.so", out _libEglHandle);

            if (_libGlHandle != IntPtr.Zero &&
                (NativeLibrary.TryGetExport(_libGlHandle, "gl4es_GetProcAddress", out IntPtr pGl4es) ||
                 NativeLibrary.TryGetExport(_libGlHandle, "glXGetProcAddress", out pGl4es)))
            {
                _gl4esGetProc = Marshal.GetDelegateForFunctionPointer<GetProcAddrDel>(pGl4es);
            }
            if (_libEglHandle != IntPtr.Zero &&
                NativeLibrary.TryGetExport(_libEglHandle, "eglGetProcAddress", out IntPtr pEgl))
            {
                _eglGetProc = Marshal.GetDelegateForFunctionPointer<GetProcAddrDel>(pEgl);
            }

            try { Toolkit.Init(new ToolkitOptions { Backend = PlatformBackend.PreferNative }); } catch { }

            var eglCtx = EGL14.EglGetCurrentContext();
            var handle = new ContextHandle(eglCtx != null ? eglCtx.Handle : new IntPtr(1));
            _glContext = new GraphicsContext(handle, name =>
            {
                if (_gl4esGetProc != null)
                {
                    IntPtr p = _gl4esGetProc(name);
                    if (p != IntPtr.Zero) return p;
                }
                if (_libGlHandle != IntPtr.Zero && NativeLibrary.TryGetExport(_libGlHandle, name, out IntPtr sym))
                    return sym;
                return _eglGetProc != null ? _eglGetProc(name) : IntPtr.Zero;
            }, () => handle);

            // GLSurfaceView has already bound the active EGL context & surface on this thread.

            _glContext.LoadAll();

            string glVer = GL.GetString(StringName.Version) ?? "unknown";
            string glRen = GL.GetString(StringName.Renderer) ?? "unknown";
            CrashLogger.Log($"GL4ES Active -> Renderer: {glRen} | Version: {glVer}");
        }

        private static void CopyAssetTree(Android.Content.Res.AssetManager assets, string assetPath, string targetPath)
        {
            string[]? entries = null;
            try { entries = assets.List(assetPath); } catch { }

            if (entries != null && entries.Length > 0)
            {
                Directory.CreateDirectory(targetPath);
                foreach (string entry in entries)
                {
                    string childAsset = string.IsNullOrEmpty(assetPath) ? entry : $"{assetPath}/{entry}";
                    string childTarget = Path.Combine(targetPath, entry);
                    CopyAssetTree(assets, childAsset, childTarget);
                }
            }
            else
            {
                try
                {
                    using var inStream = assets.Open(assetPath);
                    string? parent = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    using var outStream = File.Create(targetPath);
                    inStream.CopyTo(outStream);
                }
                catch { }
            }
        }

        private static bool TryExtractZipAsset(Android.Content.Res.AssetManager assets, string assetName, string targetDir)
        {
            try
            {
                using var stream = assets.Open(assetName);
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
                Directory.CreateDirectory(targetDir);
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string destPath = Path.Combine(targetDir, entry.FullName.Replace('\\', '/'));
                    string? parent = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    using var entryStream = entry.Open();
                    using var outStream = File.Create(destPath);
                    entryStream.CopyTo(outStream);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void EnsureDataAssetsExtracted(string dataFolder)
        {
            if (string.IsNullOrEmpty(dataFolder)) return;
            try
            {
                var assets = Android.App.Application.Context?.Assets;
                if (assets == null) return;

                string compatDir = Path.Combine(dataFolder, "Compatibility");
                string shadersDir = Path.Combine(dataFolder, "Shaders");
                string stampFile = Path.Combine(dataFolder, ".v23_ready");
                bool hasXml = File.Exists(stampFile) && Directory.Exists(compatDir) &&
                              Directory.GetFiles(compatDir, "*.xml", SearchOption.AllDirectories).Length > 0;

                if (!hasXml || !Directory.Exists(shadersDir))
                {
                    CrashLogger.Log($"Extracting Data assets to: {dataFolder}");
                    if (!TryExtractZipAsset(assets, "openbve_data.zip", dataFolder) &&
                        !TryExtractZipAsset(assets, "Assets/openbve_data.zip", dataFolder))
                    {
                        CopyAssetTree(assets, "Data", dataFolder);
                        CopyAssetTree(assets, "Assets/Data", dataFolder);
                    }
                    try { File.WriteAllText(stampFile, "ok"); } catch { }
                }

                CopyAssetTree(assets, "Shaders", shadersDir);
                CopyAssetTree(assets, "Assets/Shaders", shadersDir);

                var xmlFiles = Directory.Exists(compatDir)
                    ? Directory.GetFiles(compatDir, "*.xml", SearchOption.AllDirectories)
                    : Array.Empty<string>();
                string sampleXml = xmlFiles.Length > 0 ? Path.GetRelativePath(dataFolder, xmlFiles[0]) : "none";
                CrashLogger.Log($"Data assets ready: XMLs={xmlFiles.Length} | Sample={sampleXml}");
            }
            catch (Exception ex)
            {
                CrashLogger.Log("EnsureDataAssetsExtracted warning: " + ex.Message);
            }
        }

        private static Encoding DetectBveEncoding(string filePath, Encoding fallback)
        {
            try
            {
                if (!File.Exists(filePath)) return fallback;
                byte[] raw = File.ReadAllBytes(filePath);
                if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
                    return Encoding.UTF8;
                new UTF8Encoding(false, true).GetString(raw);
                return Encoding.UTF8;
            }
            catch
            {
                try { return Encoding.GetEncoding(932); }
                catch { return fallback; }
            }
        }

        private static string? FindChildDirIgnoreCase(string parentDir, string childName)
        {
            try
            {
                if (string.IsNullOrEmpty(parentDir) || !Directory.Exists(parentDir)) return null;
                string exact = Path.Combine(parentDir, childName);
                if (Directory.Exists(exact)) return exact;
                return Directory.EnumerateDirectories(parentDir)
                    .FirstOrDefault(d => string.Equals(Path.GetFileName(d), childName, StringComparison.OrdinalIgnoreCase));
            }
            catch { return null; }
        }

        public static void LoadRouteAndTrain(string dataFolder, string routePath, string trainPath, int viewDist, Encoding encoding, Action<string> onProgress)
        {
            IsReady = false;
            _loggedFirstFrame = false;
            LastHostError = null;
            _speedMps = 0.0;
            _powerNotch = 0;
            _brakeNotch = 4;
            _reverser = 0;

            encoding = DetectBveEncoding(routePath, encoding ?? Encoding.UTF8);
            EnsureDataAssetsExtracted(dataFolder);

            CrashLogger.Log("Step 3a: Initializing AndroidHost, FileSystem, Options, Renderer...");
            _host = new AndroidHost(TexPlugins, ObjPlugins, SndPlugins);
            _host.InitAndroidHostTextures();

            string appBase = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            string settingsDir = Path.Combine(appBase, "Settings");
            Directory.CreateDirectory(settingsDir);

            var fs = CreateAndroidFileSystem(_host, dataFolder, settingsDir, appBase);
            try { CrashLogger.Log($"FileSystem ready: DataFolder={fs.DataFolder} | SignalsDir={fs.GetDataFolder("Compatibility", "Signals")}"); } catch { }

            _options = new AndroidOptions(_host);
            _options.InitAndroidFields(_host, _options, fs);
            _options.ApplyAndroidDefaults(viewDist);

            _renderer = new AndroidRenderer(_host, _options, fs);
            _host.Renderer = _renderer;
            _host.InitAndroidFields(_host, _options, fs);
            _renderer.InitAndroidFields(_host, _options, fs);

            if (_renderer.Screen != null)
            {
                _renderer.Screen.Width = 1280;
                _renderer.Screen.Height = 720;
            }
            if (_renderer.Camera != null)
            {
                _renderer.Camera.VerticalViewingAngle = 45.0 * Math.PI / 180.0;
                _renderer.Camera.HorizontalViewingAngle = 70.0 * Math.PI / 180.0;
                _renderer.Camera.ForwardViewingDistance = viewDist;
                _renderer.Camera.BackwardViewingDistance = viewDist;
            }

            RunOnGlThread(() => _renderer.CallPreInitialize());
            CrashLogger.Log("Step 3b: Renderer & GLES 2.0 Shader initialized");

            onProgress("3/4 Memuat plugin OpenBVE & BVE 5.8...");
            LoadPlugins(_host, fs, _options, _renderer);

            onProgress("4/4 Memuat rute & objek 3D...");
            CrashLogger.Log("Step 3d: Creating CurrentRoute...");
            _currentRoute = CreateCurrentRoute(_host, _renderer, _options, fs);
            object routeObj = _currentRoute;

            var rPlugin = RoutePlugins.FirstOrDefault(p => p.CanLoadRoute(routePath));
            if (rPlugin == null)
                throw new Exception("Plugin rute tidak ditemukan untuk: " + Path.GetFileName(routePath));

            string railwayDir = FindRailwayRoot(routePath);
            string objectDir = FindChildDirIgnoreCase(railwayDir, "Object")
                ?? FindChildDirIgnoreCase(railwayDir, "Structures")
                ?? Path.Combine(railwayDir, "Object");
            string soundDir = FindChildDirIgnoreCase(railwayDir, "Sound")
                ?? FindChildDirIgnoreCase(railwayDir, "Sounds")
                ?? Path.Combine(railwayDir, "Sound");

            CrashLogger.Log($"Step 4a: Loading {Path.GetFileName(routePath)} via {rPlugin.GetType().Name} | Obj={objectDir}");
            bool ok = rPlugin.LoadRoute(routePath, encoding, trainPath, objectDir, soundDir, false, ref routeObj);
            if (routeObj is CurrentRoute updatedRoute)
                _currentRoute = updatedRoute;

            int trackElements = (_currentRoute.Tracks != null && _currentRoute.Tracks.ContainsKey(0) && _currentRoute.Tracks[0].Elements != null)
                ? _currentRoute.Tracks[0].Elements.Length : 0;

            CrashLogger.Log($"Step 4b: LoadRoute returned ok={ok}, trackElements={trackElements}");
            if (!ok)
            {
                if (trackElements > 0)
                {
                    CrashLogger.Log($"Step 4b WARNING: LoadRoute returned ok=False ({LastHostError}), tetapi {trackElements} trackElements sudah terbentuk — melanjutkan simulasi!");
                }
                else
                {
                    string detail = string.IsNullOrWhiteSpace(LastHostError) ? "" : $" -> {LastHostError}";
                    throw new Exception("Gagal mem-parsing rute: " + Path.GetFileName(routePath) + detail);
                }
            }

            RunOnGlThread(() =>
            {
                CrashLogger.Log("Step 4b1: CallPostInitialize...");
                try { _renderer.CallPostInitialize(_currentRoute); }
                catch (Exception ex1) { CrashLogger.Log("Step 4b1 warning: " + ex1); }

                CrashLogger.Log("Step 4b2: PositionSpawnAndTrain...");
                PositionSpawnAndTrain(trainPath, encoding, viewDist);

                IsReady = true;
                CrashLogger.Log("Step 4b3: Resize viewport...");
                Resize(1280, 720);
                CrashLogger.Log("Step 4b4: Simulation ready for 3D rendering!");
            });
        }

        private static string FindRailwayRoot(string routePath)
        {
            var ancestors = new List<DirectoryInfo>();
            for (var d = new DirectoryInfo(Path.GetDirectoryName(routePath)!); d != null; d = d.Parent)
                ancestors.Add(d);

            var namedRailway = ancestors.FirstOrDefault(d => string.Equals(d.Name, "Railway", StringComparison.OrdinalIgnoreCase));
            if (namedRailway != null) return namedRailway.FullName;

            var bothObjSnd = ancestors.FirstOrDefault(d =>
                FindChildDirIgnoreCase(d.FullName, "Object") != null &&
                FindChildDirIgnoreCase(d.FullName, "Sound") != null);
            if (bothObjSnd != null) return bothObjSnd.FullName;

            var anyObjSnd = ancestors.FirstOrDefault(d =>
                FindChildDirIgnoreCase(d.FullName, "Object") != null ||
                FindChildDirIgnoreCase(d.FullName, "Sound") != null);
            if (anyObjSnd != null) return anyObjSnd.FullName;

            var anyStruct = ancestors.FirstOrDefault(d =>
                FindChildDirIgnoreCase(d.FullName, "Structures") != null);
            if (anyStruct != null) return anyStruct.FullName;

            return Path.GetDirectoryName(routePath) ?? "";
        }

        private static void PositionSpawnAndTrain(string trainPath, Encoding encoding, int viewDist)
        {
            if (_currentRoute == null || _renderer == null) return;

            _trackPos = 0.0;
            try
            {
                if (_currentRoute.Stations != null && _currentRoute.Stations.Length > 0)
                    _trackPos = _currentRoute.Stations[0].DefaultTrackPosition;
            }
            catch { _trackPos = 0.0; }

            GetTrackFrame(_trackPos, out var pos, out var dir, out var up, out var side);

            if (_host != null && !string.IsNullOrEmpty(trainPath) && Directory.Exists(trainPath))
            {
                string? extCfg = Directory.EnumerateFiles(trainPath)
                    .FirstOrDefault(f => string.Equals(Path.GetFileName(f), "extensions.cfg", StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrEmpty(extCfg) && File.Exists(extCfg))
                {
                    Encoding cfgEnc = DetectBveEncoding(extCfg, encoding);
                    double zOffset = 0.0;
                    foreach (string rawLine in File.ReadAllLines(extCfg, cfgEnc))
                    {
                        string line = rawLine.Trim();
                        int semi = line.IndexOf(';');
                        if (semi >= 0) line = line.Substring(0, semi).Trim();
                        if (line.StartsWith("Object", StringComparison.OrdinalIgnoreCase) && line.Contains('='))
                        {
                            string relObj = line.Split('=', 2)[1].Trim();
                            string fullObj = Path.Combine(trainPath, relObj.Replace('\\', '/'));
                            if (_host.LoadObject(fullObj, cfgEnc, out UnifiedObject uObj) && uObj != null)
                            {
                                PlaceUnifiedObject(uObj, pos - dir * zOffset, dir, up, side);
                                zOffset += 20.0;
                            }
                        }
                    }
                }
            }

            if (_renderer.Camera != null)
            {
                _renderer.Camera.AbsolutePosition = pos + up * 2.6;
                _renderer.Camera.AbsoluteDirection = dir;
                _renderer.Camera.AbsoluteUp = up;
                _renderer.Camera.AbsoluteSide = side;
                try
                {
                    _renderer.Camera.ForwardViewingDistance = viewDist;
                    _renderer.Camera.BackwardViewingDistance = viewDist;
                }
                catch { }
            }

            _renderer.SetAndroidRoute(_currentRoute);
            EnsureRouteBackgroundInitialized(_currentRoute);
            try
            {
                _renderer.UpdateViewingDistances(viewDist);
                CrashLogger.Log($"Step 4c UpdateViewingDistances OK -> Vis=[{DescribeCollections(_renderer.VisibleObjects)}]");
            }
            catch (Exception uvdEx)
            {
                CrashLogger.Log("Step 4c UpdateViewingDistances warning: " + uvdEx.GetType().Name + ": " + uvdEx.Message + "\n" + uvdEx.StackTrace);
            }
            if (CountVisibleFaces(_renderer.VisibleObjects) == 0)
            {
                PopulateVisibleObjectsFallback(_renderer, _currentRoute, viewDist);
            }
            CrashLogger.Log($"Step 4c: Spawned at TrackPos={_trackPos:F1}m | Pos=({pos.X:F1},{pos.Y:F1},{pos.Z:F1})");
        }

        private static void GetTrackFrame(double trackPosition, out Vector3 pos, out Vector3 dir, out Vector3 up, out Vector3 side)
        {
            pos = new Vector3(0, 0, 0);
            dir = new Vector3(0, 0, 1);
            up = new Vector3(0, 1, 0);
            side = new Vector3(1, 0, 0);

            if (_currentRoute?.Tracks == null || !_currentRoute.Tracks.ContainsKey(0)) return;
            var elems = _currentRoute.Tracks[0].Elements;
            if (elems == null || elems.Length == 0) return;

            try
            {
                int idx = 0;
                for (int i = 0; i < elems.Length - 1; i++)
                {
                    if (elems[i + 1].StartingTrackPosition > trackPosition)
                    {
                        idx = i;
                        break;
                    }
                    idx = i;
                }

                var el = elems[idx];
                double delta = trackPosition - el.StartingTrackPosition;
                dir = el.WorldDirection;
                up = el.WorldUp;
                side = el.WorldSide;
                pos = el.WorldPosition + dir * delta;
            }
            catch { }
        }

        private static void StepPhysicsAndCamera(double dt)
        {
            _fpsSmoothed = _fpsSmoothed * 0.9 + (1.0 / Math.Max(dt, 0.001)) * 0.1;

            double accel = 0.0;
            if (_brakeNotch > 0)
            {
                double brakeDecel = _brakeNotch == 9 ? 1.45 : (_brakeNotch * 0.14);
                accel = -Math.Sign(_speedMps) * brakeDecel;
                if (Math.Abs(_speedMps) < 0.05) _speedMps = 0.0;
            }
            else if (_powerNotch > 0 && _reverser != 0)
            {
                double maxSpeed = 33.3;
                if (Math.Abs(_speedMps) < maxSpeed)
                    accel = _reverser * (_powerNotch * 0.28);
            }
            else
            {
                accel = -_speedMps * 0.012;
                if (Math.Abs(_speedMps) < 0.02) _speedMps = 0.0;
            }

            _speedMps += accel * dt;
            if (_reverser == 1 && _speedMps < 0) _speedMps = 0;
            if (_reverser == -1 && _speedMps > 0) _speedMps = 0;

            _trackPos += _speedMps * dt;
            if (_trackPos < 0) _trackPos = 0;

            if (_renderer?.Camera == null) return;

            GetTrackFrame(_trackPos, out var trackPos3, out var trackDir, out var trackUp, out var trackSide);

            Vector3 lookDir = trackDir;
            if (Math.Abs(_lookYaw) > 0.001 || Math.Abs(_lookPitch) > 0.001)
            {
                double cy = Math.Cos(_lookYaw);
                double sy = Math.Sin(_lookYaw);
                Vector3 yawDir = trackDir * cy + trackSide * sy;

                double cp = Math.Cos(_lookPitch);
                double sp = Math.Sin(_lookPitch);
                lookDir = yawDir * cp - trackUp * sp;
                lookDir.Normalize();
            }

            Vector3 camOffset = _cameraMode switch
            {
                1 => trackUp * 3.8 - trackDir * 14.0,
                2 => trackUp * 8.0 + trackSide * 6.0,
                _ => trackUp * 2.6 - trackSide * 0.65
            };

            _renderer.Camera.AbsolutePosition = trackPos3 + camOffset;
            _renderer.Camera.AbsoluteDirection = lookDir;
            _renderer.Camera.AbsoluteUp = trackUp;
            _renderer.Camera.AbsoluteSide = trackSide;
        }

        public static void Resize(int w, int h)
        {
            if (!IsReady || _renderer == null || w <= 0 || h <= 0) return;
            try
            {
                if (_renderer.Screen != null)
                {
                    _renderer.Screen.Width = w;
                    _renderer.Screen.Height = h;
                }
                GL.Viewport(0, 0, w, h);
                _renderer.UpdateViewport((ViewportChangeMode)0);
            }
            catch (Exception ex)
            {
                CrashLogger.Log("Resize warning: " + ex.Message);
            }
        }

        public static void RenderFrame(double dt)
        {
            if (!_loggedFirstDrawTick)
            {
                _loggedFirstDrawTick = true;
                CrashLogger.Log($"GLThread: first OnDrawFrame active (tid={Environment.CurrentManagedThreadId})");
            }
            ProcessGlQueue();
            if (!IsReady || _renderer == null)
            {
                try
                {
                    GL.ClearColor(0.06f, 0.09f, 0.16f, 1.0f);
                    GL.Clear(ClearBufferMask.ColorBufferBit);
                }
                catch { }
                Thread.Sleep(16);
                return;
            }

            StepPhysicsAndCamera(dt);

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Texture2D);
            GL.ClearColor(0.45f, 0.68f, 0.92f, 1.0f);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            try
            {
                UpdateCameraVisibilityIfNeeded();
                _renderer.DoRender(dt);
                if (!_loggedFirstFrame)
                {
                    _loggedFirstFrame = true;
                    var glErr = GL.GetError();
                    CrashLogger.Log($"Frame 1 rendered (GL_ERR={glErr}) -> Vis=[{DescribeCollections(_renderer.VisibleObjects)}]");
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFirstFrame)
                {
                    _loggedFirstFrame = true;
                    CrashLogger.Log("RenderFrame error: " + ex);
                }
            }

            GL.Flush();
        }

        private static string DescribeCollections(object? target)
        {
            if (target == null) return "null";
            var parts = new List<string>();
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            for (Type? t = target.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var f in t.GetFields(flags | BindingFlags.DeclaredOnly))
                {
                    try
                    {
                        if (f.GetValue(target) is ICollection col)
                            parts.Add($"{f.Name}={col.Count}");
                    }
                    catch { }
                }
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "none";
        }

        private static double _lastVisUpdatePos = double.NaN;

        private static void UpdateCameraVisibilityIfNeeded()
        {
            if (_renderer == null || _currentRoute == null) return;
            if (!double.IsNaN(_lastVisUpdatePos) && Math.Abs(_trackPos - _lastVisUpdatePos) < 25.0)
                return;
            _lastVisUpdatePos = _trackPos;
            double vd = _renderer.Camera != null && _renderer.Camera.ForwardViewingDistance > 50
                ? _renderer.Camera.ForwardViewingDistance : 600.0;
            try
            {
                _renderer.UpdateViewingDistances(vd);
            }
            catch { }
            if (CountVisibleFaces(_renderer.VisibleObjects) == 0)
            {
                PopulateVisibleObjectsFallback(_renderer, _currentRoute, vd);
            }
        }

        private static void EnsureRouteBackgroundInitialized(CurrentRoute? route)
        {
            if (route == null) return;
            try
            {
                const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var bgField = route.GetType().GetField("CurrentBackground", bf);
                var bgProp = route.GetType().GetProperty("CurrentBackground", bf);
                object? curBg = bgField != null ? bgField.GetValue(route) : bgProp?.GetValue(route);
                if (curBg == null)
                {
                    Type? bgType = bgField?.FieldType ?? bgProp?.PropertyType;
                    if (bgType != null)
                    {
                        var ctor = bgType.GetConstructors(bf).OrderBy(c => c.GetParameters().Length).FirstOrDefault();
                        if (ctor != null)
                        {
                            var args = ctor.GetParameters().Select(p =>
                                p.ParameterType == typeof(double) ? (object)600.0 :
                                p.ParameterType == typeof(int) ? (object)0 :
                                p.ParameterType == typeof(bool) ? (object)false :
                                p.ParameterType == typeof(string) ? (object)string.Empty :
                                (p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)).ToArray();
                            object? inst = ctor.Invoke(args);
                            if (inst != null)
                            {
                                if (bgField != null) bgField.SetValue(route, inst);
                                else if (bgProp != null && bgProp.CanWrite) bgProp.SetValue(route, inst);
                                CrashLogger.Log("EnsureRouteBackgroundInitialized: created default " + bgType.Name);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CrashLogger.Log("EnsureRouteBackgroundInitialized warning: " + ex.Message);
            }
        }

        private static int CountVisibleFaces(object? vis)
        {
            if (vis == null) return 0;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            int total = 0;
            for (Type? t = vis.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var f in t.GetFields(flags | BindingFlags.DeclaredOnly))
                {
                    if (!f.Name.Contains("Face", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        if (f.GetValue(vis) is ICollection col)
                            total += col.Count;
                    }
                    catch { }
                }
            }
            return total;
        }

        private static void PopulateVisibleObjectsFallback(AndroidRenderer renderer, CurrentRoute? route, double viewDist)
        {
            try
            {
                var vis = renderer.VisibleObjects;
                if (vis == null) return;
                const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var showMethods = vis.GetType().GetMethods(bf)
                    .Where(m => m.Name.Contains("Show", StringComparison.OrdinalIgnoreCase) ||
                                m.Name.Contains("Add", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var candidateEnumerables = new List<(string Src, IEnumerable Items)>();

                void CollectFromInstance(string label, object? target)
                {
                    if (target == null) return;
                    for (Type? t = target.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    {
                        foreach (var f in t.GetFields(bf | BindingFlags.DeclaredOnly))
                        {
                            try
                            {
                                object? val = f.GetValue(target);
                                if (val is IEnumerable en && !(val is string))
                                    candidateEnumerables.Add(($"{label}.{f.Name}", en));
                            }
                            catch { }
                        }
                    }
                }

                CollectFromInstance("Renderer", renderer);
                CollectFromInstance("Route", route);

                var omTypes = AppDomain.CurrentDomain.GetAssemblies()
                    .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                    .Where(t => t.Name == "ObjectManager")
                    .ToList();
                foreach (var omType in omTypes)
                foreach (var f in omType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    try
                    {
                        object? val = f.GetValue(null);
                        if (val is IEnumerable en && !(val is string))
                            candidateEnumerables.Add(($"OM.{f.Name}", en));
                    }
                    catch { }
                }

                var camPos = renderer.Camera != null ? renderer.Camera.AbsolutePosition : new Vector3(0, 0, 0);
                double maxDistSq = (viewDist + 150.0) * (viewDist + 150.0);
                int added = 0;
                var foundSources = new List<string>();

                foreach (var (srcName, enumerable) in candidateEnumerables)
                {
                    int srcAdded = 0;
                    foreach (object? entry in enumerable)
                    {
                        if (entry == null) continue;
                        object? item = entry;
                        if (entry is DictionaryEntry de) item = de.Value;
                        else
                        {
                            var valProp = entry.GetType().GetProperty("Value");
                            if (valProp != null && entry.GetType().Name.StartsWith("KeyValuePair"))
                                item = valProp.GetValue(entry);
                        }
                        if (item == null) continue;

                        object? objState = item;
                        var innerObj = item.GetType().GetField("Object", bf)?.GetValue(item)
                                       ?? item.GetType().GetProperty("Object", bf)?.GetValue(item);
                        if (innerObj != null && innerObj.GetType().Name.Contains("ObjectState"))
                            objState = innerObj;

                        if (!objState.GetType().Name.Contains("ObjectState")) continue;

                        var wpObj = objState.GetType().GetField("WorldPosition", bf)?.GetValue(objState)
                                    ?? objState.GetType().GetProperty("WorldPosition", bf)?.GetValue(objState);
                        if (wpObj is Vector3 wp)
                        {
                            double dx = wp.X - camPos.X;
                            double dy = wp.Y - camPos.Y;
                            double dz = wp.Z - camPos.Z;
                            if (dx * dx + dy * dy + dz * dz > maxDistSq) continue;
                        }

                        var mShow = showMethods.FirstOrDefault(m =>
                        {
                            var ps = m.GetParameters();
                            return ps.Length >= 1 && ps[0].ParameterType.IsInstanceOfType(objState);
                        });
                        if (mShow != null)
                        {
                            var ps = mShow.GetParameters();
                            var callArgs = new object?[ps.Length];
                            callArgs[0] = objState;
                            for (int i = 1; i < ps.Length; i++)
                            {
                                var pt = ps[i].ParameterType;
                                if (pt.IsEnum)
                                    callArgs[i] = Enum.ToObject(pt, srcName.Contains("Dynamic", StringComparison.OrdinalIgnoreCase) ? 2 : 1);
                                else
                                    callArgs[i] = pt.IsValueType ? Activator.CreateInstance(pt) : null;
                            }
                            mShow.Invoke(vis, callArgs);
                            added++;
                            srcAdded++;
                        }
                    }
                    if (srcAdded > 0) foundSources.Add($"{srcName}:{srcAdded}");
                }
                if (added > 0)
                {
                    foreach (var um in vis.GetType().GetMethods(bf))
                    {
                        if (um.DeclaringType == typeof(object) || um.IsSpecialName) continue;
                        if (!um.Name.StartsWith("Update", StringComparison.OrdinalIgnoreCase) &&
                            !um.Name.StartsWith("Sort", StringComparison.OrdinalIgnoreCase)) continue;
                        var ups = um.GetParameters();
                        try
                        {
                            if (ups.Length == 0) um.Invoke(vis, null);
                            else if (ups.Length == 1 && ups[0].ParameterType == typeof(double)) um.Invoke(vis, new object[] { 0.0 });
                        }
                        catch { }
                    }
                }
                CrashLogger.Log($"PopulateVisibleObjectsFallback: injected {added} ObjectStates [{string.Join(", ", foundSources)}] -> Vis=[{DescribeCollections(vis)}]");
            }
            catch (Exception fbEx)
            {
                CrashLogger.Log("PopulateVisibleObjectsFallback warning: " + fbEx.Message);
            }
        }
    }
}
