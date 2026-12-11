using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;

namespace OpenBveAndroid
{
    [Activity(
        Label = "OpenBVE",
        MainLauncher = true,
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
    public class MainActivity : Activity
    {
        private readonly string BaseDir = "/storage/emulated/0/OpenBVE";
        private List<string> routePaths = new List<string>();
        private List<string> trainPaths = new List<string>();
        private string selectedRoute = "";
        private string selectedTrain = "";

        private LinearLayout panelStart = null!;
        private ScrollView panelOptions = null!;
        private ScrollView panelControls = null!;
        private ListView listRoutes = null!;
        private ListView listTrains = null!;
        private ImageView imgRoutePreview = null!;
        private ImageView imgTrainPreview = null!;
        private TextView txtRouteDesc = null!;
        private TextView txtTrainDesc = null!;
        private TextView txtSelectedSummary = null!;
        private Spinner spinEncoding = null!;
        private Spinner spinTexQuality = null!;
        private Spinner spinMouseSensi = null!;
        private SeekBar seekViewDist = null!;
        private TextView txtViewDistVal = null!;
        private Switch swVsync = null!;
        private Switch swMouseMascon = null!;
        private Switch swTouchOverlay = null!;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            SetContentView(Resource.Layout.activity_main);

            BindViews();
            SetupSpinnersAndTabs();
            EnsureStoragePermissionAndLoad();
        }

        private void BindViews()
        {
            panelStart = FindViewById<LinearLayout>(Resource.Id.panelStart)!;
            panelOptions = FindViewById<ScrollView>(Resource.Id.panelOptions)!;
            panelControls = FindViewById<ScrollView>(Resource.Id.panelControls)!;
            listRoutes = FindViewById<ListView>(Resource.Id.listRoutes)!;
            listTrains = FindViewById<ListView>(Resource.Id.listTrains)!;
            imgRoutePreview = FindViewById<ImageView>(Resource.Id.imgRoutePreview)!;
            imgTrainPreview = FindViewById<ImageView>(Resource.Id.imgTrainPreview)!;
            txtRouteDesc = FindViewById<TextView>(Resource.Id.txtRouteDesc)!;
            txtTrainDesc = FindViewById<TextView>(Resource.Id.txtTrainDesc)!;
            txtSelectedSummary = FindViewById<TextView>(Resource.Id.txtSelectedSummary)!;
            spinEncoding = FindViewById<Spinner>(Resource.Id.spinEncoding)!;
            spinTexQuality = FindViewById<Spinner>(Resource.Id.spinTexQuality)!;
            spinMouseSensi = FindViewById<Spinner>(Resource.Id.spinMouseSensi)!;
            seekViewDist = FindViewById<SeekBar>(Resource.Id.seekViewDist)!;
            txtViewDistVal = FindViewById<TextView>(Resource.Id.txtViewDistVal)!;
            swVsync = FindViewById<Switch>(Resource.Id.swVsync)!;
            swMouseMascon = FindViewById<Switch>(Resource.Id.swMouseMascon)!;
            swTouchOverlay = FindViewById<Switch>(Resource.Id.swTouchOverlay)!;

            FindViewById<Button>(Resource.Id.btnTabStart)!.Click += (_, _) => SwitchTab(0);
            FindViewById<Button>(Resource.Id.btnTabOptions)!.Click += (_, _) => SwitchTab(1);
            FindViewById<Button>(Resource.Id.btnTabControls)!.Click += (_, _) => SwitchTab(2);
            FindViewById<Button>(Resource.Id.btnStart)!.Click += (_, _) => LaunchOpenBveSimulation();

            seekViewDist.ProgressChanged += (_, e) =>
            {
                int dist = 400 + e.Progress;
                txtViewDistVal.Text = $"Viewing Distance (Jarak Pandang): {dist} m";
            };
        }

        private void SwitchTab(int index)
        {
            panelStart.Visibility = index == 0 ? ViewStates.Visible : ViewStates.Gone;
            panelOptions.Visibility = index == 1 ? ViewStates.Visible : ViewStates.Gone;
            panelControls.Visibility = index == 2 ? ViewStates.Visible : ViewStates.Gone;
        }

        private void SetupSpinnersAndTabs()
        {
            spinEncoding.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerDropDownItem,
                new[] { "Shift-JIS (Jepang)", "UTF-8" });

            spinTexQuality.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerDropDownItem,
                new[] { "Hemat RAM Mali (Shrink 2x)", "Normal PC (Shrink 1x)", "Ultra Ringan (Shrink 4x)" });

            spinMouseSensi.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerDropDownItem,
                new[] { "2 Notch / Klik (Zuiki)", "1 Notch / Klik (Presisi)", "3 Notch / Klik (Cepat)" });
        }

        private void EnsureStoragePermissionAndLoad()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R && !Android.OS.Environment.IsExternalStorageManager)
            {
                var intent = new Intent(Settings.ActionManageAppAllFilesAccessPermission);
                intent.SetData(Android.Net.Uri.Parse($"package:{PackageName}"));
                StartActivity(intent);
                Toast.MakeText(this, "Izinkan akses semua file untuk membaca /sdcard/OpenBVE", ToastLength.Long)?.Show();
                return;
            }
            LoadAddonsFromSdcard();
        }

        protected override void OnResume()
        {
            base.OnResume();
            if (routePaths.Count == 0 && (Build.VERSION.SdkInt < BuildVersionCodes.R || Android.OS.Environment.IsExternalStorageManager))
            {
                LoadAddonsFromSdcard();
            }
        }

        private Encoding GetCurrentEncoding() =>
            spinEncoding.SelectedItemPosition == 0 ? Encoding.GetEncoding(932) : Encoding.UTF8;

        private void LoadAddonsFromSdcard()
        {
            string routeDir = System.IO.Path.Combine(BaseDir, "Railway", "Route");
            string trainDir = System.IO.Path.Combine(BaseDir, "Train");
            Directory.CreateDirectory(routeDir);
            Directory.CreateDirectory(trainDir);

            routePaths = Directory.GetFiles(routeDir, "*.*", SearchOption.AllDirectories)
                .Where(f =>
                    f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ||
                    f.EndsWith(".rw", StringComparison.OrdinalIgnoreCase) ||
                    (f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && IsBve5Scenario(f)))
                .OrderBy(f => f)
                .ToList();

            trainPaths = Directory.GetDirectories(trainDir, "*", SearchOption.AllDirectories)
                .Where(d =>
                    File.Exists(System.IO.Path.Combine(d, "train.dat")) ||
                    IsBve5TrainFolder(d))
                .OrderBy(d => d)
                .ToList();

            var routeNames = routePaths.Select(f =>
            {
                string tag = f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? "[BVE5] " : "";
                return tag + System.IO.Path.GetFileName(f);
            }).ToList();

            var trainNames = trainPaths.Select(d =>
            {
                string tag = !File.Exists(System.IO.Path.Combine(d, "train.dat")) ? "[BVE5] " : "";
                return tag + System.IO.Path.GetFileName(d);
            }).ToList();

            listRoutes.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleListItemActivated1, routeNames!);
            listTrains.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleListItemActivated1, trainNames!);

            listRoutes.ItemClick += (_, e) =>
            {
                selectedRoute = routePaths[e.Position];
                UpdateRoutePreview(selectedRoute);
                UpdateSummary();
            };

            listTrains.ItemClick += (_, e) =>
            {
                selectedTrain = trainPaths[e.Position];
                UpdateTrainPreview(selectedTrain);
                UpdateSummary();
            };
        }

        private bool IsBve5Scenario(string filePath)
        {
            try
            {
                using var reader = new StreamReader(filePath, Encoding.UTF8, true);
                string? firstLine = reader.ReadLine();
                return firstLine != null && firstLine.TrimStart('\uFEFF').StartsWith("BveTs Scenario", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private bool IsBve5TrainFolder(string dirPath)
        {
            try
            {
                foreach (string txt in Directory.GetFiles(dirPath, "*.txt", SearchOption.TopDirectoryOnly))
                {
                    using var reader = new StreamReader(txt, Encoding.UTF8, true);
                    string? firstLine = reader.ReadLine();
                    if (firstLine != null && firstLine.TrimStart('\uFEFF').StartsWith("BveTs Train", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private void UpdateRoutePreview(string routeFile)
        {
            string dir = System.IO.Path.GetDirectoryName(routeFile)!;
            string stem = System.IO.Path.GetFileNameWithoutExtension(routeFile);

            string? imgFile = new[] { $"{stem}.png", $"{stem}.bmp", "route.png", "route.bmp" }
                .Select(n => System.IO.Path.Combine(dir, n))
                .FirstOrDefault(File.Exists);
            imgRoutePreview.SetImageBitmap(imgFile != null ? BitmapFactory.DecodeFile(imgFile) : null);

            string? descFile = new[] { $"{stem}.txt", "route.txt" }
                .Select(n => System.IO.Path.Combine(dir, n))
                .FirstOrDefault(File.Exists);
            txtRouteDesc.Text = descFile != null ? File.ReadAllText(descFile, GetCurrentEncoding()) : stem;
        }

        private void UpdateTrainPreview(string folder)
        {
            string? imgFile = new[] { "train.png", "train.bmp" }
                .Select(n => System.IO.Path.Combine(folder, n))
                .FirstOrDefault(File.Exists);
            imgTrainPreview.SetImageBitmap(imgFile != null ? BitmapFactory.DecodeFile(imgFile) : null);

            string descFile = System.IO.Path.Combine(folder, "train.txt");
            txtTrainDesc.Text = File.Exists(descFile)
                ? File.ReadAllText(descFile, GetCurrentEncoding())
                : System.IO.Path.GetFileName(folder);
        }

        private void UpdateSummary()
        {
            string r = string.IsNullOrEmpty(selectedRoute) ? "-" : System.IO.Path.GetFileName(selectedRoute);
            string t = string.IsNullOrEmpty(selectedTrain) ? "-" : System.IO.Path.GetFileName(selectedTrain);
            txtSelectedSummary.Text = $"Route: {r}  |  Train: {t}";
        }

        private void LaunchOpenBveSimulation()
        {
            if (string.IsNullOrEmpty(selectedRoute) || string.IsNullOrEmpty(selectedTrain))
            {
                Toast.MakeText(this, "Pilih Route dan Train terlebih dahulu!", ToastLength.Short)?.Show();
                return;
            }

            string shrink = spinTexQuality.SelectedItemPosition switch
            {
                0 => "2",
                1 => "1",
                _ => "4"
            };

            int sensi = spinMouseSensi.SelectedItemPosition switch
            {
                0 => 2,
                1 => 1,
                _ => 3
            };

            var simIntent = new Intent(this, typeof(SimulationActivity));
            simIntent.PutExtra("ROUTE_PATH", selectedRoute);
            simIntent.PutExtra("TRAIN_PATH", selectedTrain);
            simIntent.PutExtra("VIEW_DIST", 400 + seekViewDist.Progress);
            simIntent.PutExtra("GL_SHRINK", shrink);
            simIntent.PutExtra("GL_VSYNC", swVsync.Checked ? "1" : "0");
            simIntent.PutExtra("MOUSE_MASCON", swMouseMascon.Checked);
            simIntent.PutExtra("MOUSE_SENSI", sensi);
            simIntent.PutExtra("TOUCH_OVERLAY", swTouchOverlay.Checked);
            simIntent.PutExtra("CODEPAGE", spinEncoding.SelectedItemPosition == 0 ? 932 : 65001);
            StartActivity(simIntent);
        }
    }
}
