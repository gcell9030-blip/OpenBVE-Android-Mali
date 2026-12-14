#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace OpenBveAndroid
{
    using Path = System.IO.Path;

    [Activity(
        Label = "OpenBVE Android",
        MainLauncher = true,
        Exported = true,
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
    public class MainActivity : Activity
    {
        private EditText _routeInput = null!;
        private EditText _trainInput = null!;
        private TextView _routePickTitle = null!;
        private TextView _routePickSub = null!;
        private TextView _trainPickTitle = null!;
        private TextView _trainPickSub = null!;
        private TextView _viewDistValue = null!;
        private TextView _statusText = null!;
        private TextView _scanStatusText = null!;

        private readonly List<string> _foundRoutes = new();
        private readonly List<string> _foundTrains = new();
        private readonly int[] _viewDistances = { 400, 600, 1000, 1500 };
        private int _selectedDistIndex = 1;
        private bool _isScanning;
        private bool _initialScanDone;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            CrashLogger.Init();
            CrashLogger.Log("=== MainActivity OnCreate ===");

            BuildUi();
            CrashLogger.Log("=== MainActivity UI Ready ===");
        }

        protected override void OnResume()
        {
            base.OnResume();
            bool granted = UpdatePermissionStatus();
            if (granted && !_initialScanDone && !_isScanning)
            {
                _initialScanDone = true;
                ScanAssetsAsync(showToast: false);
            }
        }

        private void BuildUi()
        {
            var scroll = new ScrollView(this);
            scroll.SetBackgroundColor(Color.ParseColor("#0F131A"));

            var outer = new LinearLayout(this) { Orientation = Orientation.Vertical };
            int pad = Dp(12);
            outer.SetPadding(pad, pad, pad, pad);

            // Top Header Bar
            var headerRow = new LinearLayout(this)
            {
                Orientation = Orientation.Horizontal
            };
            headerRow.SetGravity(GravityFlags.CenterVertical);

            var title = new TextView(this)
            {
                Text = "OpenBVE Android",
                TextSize = 19f
            };
            title.SetTextColor(Color.White);
            title.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
            headerRow.AddView(title, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { RightMargin = Dp(14) });

            _statusText = new TextView(this) { TextSize = 12f };
            headerRow.AddView(_statusText, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            var btnPerm = CreateButton("1. Izin Storage", "#2B5B84", (_, _) => RequestStorageAccess());
            btnPerm.TextSize = 12f;
            var btnScan = CreateButton("Scan Rute & Kereta", "#2E6F40", (_, _) => ScanAssetsAsync(showToast: true));
            btnScan.TextSize = 12f;
            headerRow.AddView(btnPerm, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(38)) { RightMargin = Dp(8) });
            headerRow.AddView(btnScan, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, Dp(38)));

            outer.AddView(headerRow);

            _scanStatusText = new TextView(this)
            {
                Text = "Menunggu pemindaian rute & kereta...",
                TextSize = 12f
            };
            _scanStatusText.SetTextColor(Color.ParseColor("#94A3B8"));
            _scanStatusText.SetPadding(0, Dp(4), 0, Dp(10));
            outer.AddView(_scanStatusText);

            // Two-column landscape workspace
            var columns = new LinearLayout(this) { Orientation = Orientation.Horizontal };

            // LEFT COLUMN: Route & Train Pickers
            var leftCol = new LinearLayout(this) { Orientation = Orientation.Vertical };

            leftCol.AddView(CreateLabel("1. Pilih Rute (.csv / .rw / BVE5 .txt) — Ketuk kotak untuk memilih & cari:"));
            var routeCard = CreateSelectorCard(
                out _routePickTitle,
                out _routePickSub,
                "Ketuk di sini untuk memilih Rute...",
                "Belum ada rute dipilih",
                () => OpenSearchablePicker(
                    "Pilih Rute OpenBVE / BVE5",
                    _foundRoutes,
                    isRoute: true,
                    selectedPath =>
                    {
                        _routeInput.Text = selectedPath;
                        UpdateRouteCard(selectedPath);
                    }));
            leftCol.AddView(routeCard);

            _routeInput = CreateEditText("/storage/emulated/0/OpenBVE/Railway/Route/");
            _routeInput.TextChanged += (_, _) => UpdateRouteCard(_routeInput.Text ?? "");
            var routeEditLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };
            leftCol.AddView(_routeInput, routeEditLp);

            leftCol.AddView(CreateLabel("2. Pilih Kereta (train.dat / extensions.cfg) — Ketuk kotak untuk memilih:"));
            var trainCard = CreateSelectorCard(
                out _trainPickTitle,
                out _trainPickSub,
                "Ketuk di sini untuk memilih Kereta...",
                "Belum ada kereta dipilih",
                () => OpenSearchablePicker(
                    "Pilih Kereta",
                    _foundTrains,
                    isRoute: false,
                    selectedPath =>
                    {
                        _trainInput.Text = selectedPath;
                        UpdateTrainCard(selectedPath);
                    }));
            leftCol.AddView(trainCard);

            _trainInput = CreateEditText("/storage/emulated/0/OpenBVE/Train/");
            _trainInput.TextChanged += (_, _) => UpdateTrainCard(_trainInput.Text ?? "");
            var trainEditLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };
            leftCol.AddView(_trainInput, trainEditLp);

            columns.AddView(leftCol, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.45f) { RightMargin = Dp(12) });

            // RIGHT COLUMN: Viewing Distance + Start + Logs
            var rightCol = new LinearLayout(this) { Orientation = Orientation.Vertical };

            rightCol.AddView(CreateLabel("3. Jarak Pandang (Viewing Distance):"));
            var distCard = new LinearLayout(this)
            {
                Orientation = Orientation.Horizontal
            };
            distCard.SetBackgroundColor(Color.ParseColor("#1B2230"));
            distCard.SetPadding(Dp(12), Dp(12), Dp(12), Dp(12));
            distCard.SetGravity(GravityFlags.CenterVertical);

            _viewDistValue = new TextView(this)
            {
                Text = "600 meter  (Ketuk untuk ubah)",
                TextSize = 14f
            };
            _viewDistValue.SetTextColor(Color.ParseColor("#38BDF8"));
            _viewDistValue.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
            distCard.AddView(_viewDistValue, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            distCard.Click += (_, _) =>
            {
                _selectedDistIndex = (_selectedDistIndex + 1) % _viewDistances.Length;
                _viewDistValue.Text = $"{_viewDistances[_selectedDistIndex]} meter  (Ketuk untuk ubah)";
            };
            rightCol.AddView(distCard);

            var btnStart = CreateButton("MULAI SIMULASI", "#DC2626", (_, _) => LaunchSimulation());
            btnStart.TextSize = 16f;
            btnStart.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
            var startLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(56)) { TopMargin = Dp(16) };
            rightCol.AddView(btnStart, startLp);

            var btnLog = CreateButton("Lihat Log Diagnostik\n(openbve_trace.txt)", "#334155", (_, _) => ShowLogDialog());
            btnLog.TextSize = 12f;
            var logLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(50)) { TopMargin = Dp(10) };
            rightCol.AddView(btnLog, logLp);

            columns.AddView(rightCol, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.0f));

            outer.AddView(columns);
            scroll.AddView(outer);
            SetContentView(scroll);
            UpdatePermissionStatus();
        }

        private LinearLayout CreateSelectorCard(out TextView titleView, out TextView subView, string defaultTitle, string defaultSub, Action onClick)
        {
            var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
            card.SetBackgroundColor(Color.ParseColor("#1B2432"));
            card.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

            titleView = new TextView(this)
            {
                Text = defaultTitle,
                TextSize = 14f
            };
            titleView.SetTextColor(Color.ParseColor("#38BDF8"));
            titleView.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
            card.AddView(titleView);

            subView = new TextView(this)
            {
                Text = defaultSub,
                TextSize = 11f
            };
            subView.SetTextColor(Color.ParseColor("#94A3B8"));
            subView.SetPadding(0, Dp(2), 0, 0);
            card.AddView(subView);

            card.Click += (_, _) => onClick();
            return card;
        }

        private void UpdateRouteCard(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                _routePickTitle.Text = "Ketuk di sini untuk memilih Rute...";
                _routePickSub.Text = "Belum ada rute dipilih";
                return;
            }
            string file = Path.GetFileName(path);
            string pack = Path.GetFileName(Path.GetDirectoryName(path) ?? "");
            _routePickTitle.Text = string.IsNullOrEmpty(file) ? path : $"{file}   [GANTI]";
            _routePickSub.Text = string.IsNullOrEmpty(pack) ? path : $"Pack: {pack}";
        }

        private void UpdateTrainCard(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                _trainPickTitle.Text = "Ketuk di sini untuk memilih Kereta...";
                _trainPickSub.Text = "Belum ada kereta dipilih";
                return;
            }
            string folder = Path.GetFileName(path.TrimEnd('/'));
            _trainPickTitle.Text = string.IsNullOrEmpty(folder) ? path : $"{folder}   [GANTI]";
            _trainPickSub.Text = path;
        }

        private void OpenSearchablePicker(string dialogTitle, List<string> items, bool isRoute, Action<string> onSelected)
        {
            if (items.Count == 0)
            {
                Toast.MakeText(this, "Daftar masih kosong. Klik 'Scan Rute & Kereta' dulu atau isi path di kolom teks.", ToastLength.Long)?.Show();
                return;
            }

            var container = new LinearLayout(this) { Orientation = Orientation.Vertical };
            container.SetBackgroundColor(Color.ParseColor("#121722"));
            container.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

            var searchBox = new EditText(this)
            {
                Hint = isRoute ? "Ketik nama rute / pack (contoh: BOO, JAKK, Yamanote)..." : "Ketik nama kereta (contoh: 205, E233, KRL)...",
                TextSize = 14f
            };
            searchBox.SetTextColor(Color.White);
            searchBox.SetHintTextColor(Color.ParseColor("#64748B"));
            searchBox.SetBackgroundColor(Color.ParseColor("#1E293B"));
            searchBox.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
            container.AddView(searchBox);

            var listView = new ListView(this);
            listView.SetBackgroundColor(Color.ParseColor("#0F131A"));
            var listLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(220)) { TopMargin = Dp(8) };
            container.AddView(listView, listLp);

            var filtered = new List<string>(items);
            string FormatItem(string p)
            {
                if (isRoute)
                {
                    string fn = Path.GetFileName(p);
                    string dir = Path.GetFileName(Path.GetDirectoryName(p) ?? "");
                    return $"{fn}\n[{dir}]";
                }
                else
                {
                    return Path.GetFileName(p.TrimEnd('/'));
                }
            }

            var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleListItem1, filtered.Select(FormatItem).ToList());
            listView.Adapter = adapter;

            searchBox.TextChanged += (_, _) =>
            {
                string q = (searchBox.Text ?? "").Trim();
                filtered.Clear();
                if (string.IsNullOrEmpty(q))
                {
                    filtered.AddRange(items);
                }
                else
                {
                    foreach (var it in items)
                    {
                        if (it.Contains(q, StringComparison.OrdinalIgnoreCase))
                            filtered.Add(it);
                    }
                }
                adapter.Clear();
                foreach (var label in filtered.Select(FormatItem))
                    adapter.Add(label);
                adapter.NotifyDataSetChanged();
            };

            var dialog = new AlertDialog.Builder(this)
                .SetTitle($"{dialogTitle} ({items.Count})")
                .SetView(container)
                .SetNegativeButton("Batal", (_, _) => { })
                .Create();

            listView.ItemClick += (_, e) =>
            {
                if (e.Position >= 0 && e.Position < filtered.Count)
                {
                    onSelected(filtered[e.Position]);
                    dialog?.Dismiss();
                }
            };

            dialog?.Show();
        }

        private bool UpdatePermissionStatus()
        {
            bool granted = HasStoragePermission();
            _statusText.Text = granted
                ? "Storage: AKTIF"
                : "Storage: BELUM AKTIF (Klik 1. Izin Storage)";
            _statusText.SetTextColor(granted ? Color.ParseColor("#6EE7B7") : Color.ParseColor("#FBBF24"));
            return granted;
        }

        private bool HasStoragePermission()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
                return Android.OS.Environment.IsExternalStorageManager;
            return CheckSelfPermission(Manifest.Permission.ReadExternalStorage) == Permission.Granted;
        }

        private void RequestStorageAccess()
        {
            try
            {
                if (Build.VERSION.SdkInt >= BuildVersionCodes.R && !Android.OS.Environment.IsExternalStorageManager)
                {
                    var intent = new Intent(Android.Provider.Settings.ActionManageAppAllFilesAccessPermission);
                    intent.SetData(Android.Net.Uri.Parse("package:" + PackageName));
                    StartActivity(intent);
                }
                else
                {
                    RequestPermissions(new[]
                    {
                        Manifest.Permission.ReadExternalStorage,
                        Manifest.Permission.WriteExternalStorage
                    }, 101);
                }
            }
            catch (Exception ex)
            {
                Toast.MakeText(this, "Gagal membuka pengaturan izin: " + ex.Message, ToastLength.Long)?.Show();
            }
        }

        private static bool IsBve5MapTxt(string filePath)
        {
            try
            {
                string name = Path.GetFileName(filePath);
                if (name.StartsWith("readme", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("license", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("station", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("timetable", StringComparison.OrdinalIgnoreCase))
                    return false;

                using var fs = File.OpenRead(filePath);
                byte[] buf = new byte[128];
                int n = fs.Read(buf, 0, buf.Length);
                if (n <= 0) return false;
                string head = Encoding.UTF8.GetString(buf, 0, n);
                return head.Contains("BveTs Map", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static IEnumerable<string> SafeWalkDirectories(string root, int maxDepth)
        {
            var queue = new Queue<(string Path, int Depth)>();
            queue.Enqueue((root, 0));

            while (queue.Count > 0)
            {
                var (current, depth) = queue.Dequeue();
                yield return current;

                if (depth >= maxDepth) continue;

                IEnumerable<string> children;
                try
                {
                    children = Directory.EnumerateDirectories(current);
                }
                catch
                {
                    continue;
                }

                foreach (string child in children)
                {
                    string name = Path.GetFileName(child);
                    if (string.IsNullOrEmpty(name) || name.StartsWith('.')) continue;
                    if (string.Equals(name, "Android", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "DCIM", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "Pictures", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "Movies", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(name, "Music", StringComparison.OrdinalIgnoreCase)) continue;
                    queue.Enqueue((child, depth + 1));
                }
            }
        }

        private void ScanAssetsAsync(bool showToast)
        {
            if (_isScanning) return;
            _isScanning = true;
            _scanStatusText.Text = "Memindai folder rute & kereta di background...";

            Task.Run(() =>
            {
                var routes = new List<string>();
                var trains = new List<string>();

                var roots = new List<string>
                {
                    "/storage/emulated/0/OpenBVE",
                    "/storage/emulated/0/OpenBve",
                    "/storage/emulated/0/Download"
                };

                try
                {
                    if (Directory.Exists("/storage"))
                    {
                        foreach (string vol in Directory.EnumerateDirectories("/storage"))
                        {
                            string volName = Path.GetFileName(vol);
                            if (string.Equals(volName, "emulated", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(volName, "self", StringComparison.OrdinalIgnoreCase))
                                continue;
                            roots.Add(Path.Combine(vol, "OpenBVE"));
                            roots.Add(Path.Combine(vol, "OpenBve"));
                            roots.Add(vol);
                        }
                    }
                }
                catch { }

                foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!Directory.Exists(root)) continue;
                    int maxDepth = string.Equals(root, "/storage/emulated/0/Download", StringComparison.OrdinalIgnoreCase) ? 4 : 5;

                    foreach (string dir in SafeWalkDirectories(root, maxDepth))
                    {
                        string name = Path.GetFileName(dir);
                        if (string.Equals(name, "Route", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(name, "Routes", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                foreach (string f in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
                                {
                                    if (f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ||
                                        f.EndsWith(".rw", StringComparison.OrdinalIgnoreCase))
                                    {
                                        routes.Add(f);
                                    }
                                    else if (f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && IsBve5MapTxt(f))
                                    {
                                        routes.Add(f);
                                    }
                                }
                            }
                            catch { }
                        }
                        else if (string.Equals(name, "Train", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(name, "Trains", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (string tDir in SafeWalkDirectories(dir, 3))
                            {
                                try
                                {
                                    bool isTrain = Directory.EnumerateFiles(tDir)
                                        .Any(f => string.Equals(Path.GetFileName(f), "train.dat", StringComparison.OrdinalIgnoreCase) ||
                                                  string.Equals(Path.GetFileName(f), "extensions.cfg", StringComparison.OrdinalIgnoreCase));
                                    if (isTrain) trains.Add(tDir);
                                }
                                catch { }
                            }
                        }
                    }
                }

                var distinctRoutes = routes.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
                var distinctTrains = trains.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();

                RunOnUiThread(() =>
                {
                    _isScanning = false;
                    _foundRoutes.Clear();
                    _foundRoutes.AddRange(distinctRoutes);
                    _foundTrains.Clear();
                    _foundTrains.AddRange(distinctTrains);

                    if (_foundRoutes.Count > 0 && (string.IsNullOrWhiteSpace(_routeInput.Text) || !File.Exists(_routeInput.Text)))
                    {
                        _routeInput.Text = _foundRoutes[0];
                        UpdateRouteCard(_foundRoutes[0]);
                    }
                    if (_foundTrains.Count > 0 && (string.IsNullOrWhiteSpace(_trainInput.Text) || !Directory.Exists(_trainInput.Text)))
                    {
                        _trainInput.Text = _foundTrains[0];
                        UpdateTrainCard(_foundTrains[0]);
                    }

                    _scanStatusText.Text = $"Selesai scan: {_foundRoutes.Count} rute & {_foundTrains.Count} kereta. Ketuk kotak Rute / Kereta untuk memilih.";
                    if (showToast)
                        Toast.MakeText(this, $"Ditemukan {_foundRoutes.Count} rute & {_foundTrains.Count} kereta", ToastLength.Short)?.Show();
                });
            });
        }

        private void LaunchSimulation()
        {
            string route = _routeInput.Text?.Trim() ?? "";
            string train = _trainInput.Text?.Trim() ?? "";

            if (string.IsNullOrEmpty(route) || !File.Exists(route))
            {
                Toast.MakeText(this, "File rute tidak ditemukan: " + route, ToastLength.Long)?.Show();
                return;
            }

            int viewDist = _viewDistances[_selectedDistIndex];

            CrashLogger.Clear();
            CrashLogger.Log($"Launching SimulationActivity -> Route={route} | Train={train} | ViewDist={viewDist}");

            var intent = new Intent(this, typeof(SimulationActivity));
            intent.PutExtra("ROUTE_PATH", route);
            intent.PutExtra("TRAIN_PATH", train);
            intent.PutExtra("VIEW_DIST", viewDist);
            StartActivity(intent);
        }

        private void ShowLogDialog()
        {
            new AlertDialog.Builder(this)
                .SetTitle("openbve_trace.txt")
                .SetMessage(CrashLogger.ReadTail())
                .SetPositiveButton("Tutup", (_, _) => { })
                .Show();
        }

        private TextView CreateLabel(string text)
        {
            var tv = new TextView(this) { Text = text, TextSize = 12f };
            tv.SetTextColor(Color.ParseColor("#CBD5E1"));
            tv.SetPadding(0, Dp(8), 0, Dp(4));
            return tv;
        }

        private EditText CreateEditText(string defaultText)
        {
            var et = new EditText(this) { Text = defaultText, TextSize = 12f };
            et.SetTextColor(Color.ParseColor("#E2E8F0"));
            et.SetBackgroundColor(Color.ParseColor("#161B26"));
            et.SetPadding(Dp(8), Dp(6), Dp(8), Dp(6));
            return et;
        }

        private Button CreateButton(string label, string hexColor, EventHandler onClick)
        {
            var btn = new Button(this) { Text = label };
            btn.SetTextColor(Color.White);
            btn.SetBackgroundColor(Color.ParseColor(hexColor));
            btn.Click += onClick;
            return btn;
        }

        private int Dp(int dp) => (int)(dp * (Resources?.DisplayMetrics?.Density ?? 1f));
    }
}
