# OpenBVE Android (Clean Architecture)

Porting **OpenBVE** untuk Android (`arm64-v8a`, .NET 8 Android + GL4ES + OpenAL Soft) dengan struktur proyek modular yang rapi dan mudah dikelola.

## Struktur Folder

```text
├── .github/workflows/build.yml    # GitHub Actions build pipeline (dengan cache GL4ES & OpenAL)
├── native/build_native.sh         # Script compile libGL.so (GL4ES) & libopenal.so
├── tools/
│   ├── prepare_openbve.py         # Clone leezer3/OpenBVE + adaptasi path Android & GDI Shim
│   ├── wire_references.py         # Hubungkan referensi OpenTK & OpenBVE DLL ke .csproj
│   └── GenBridge/                 # Generator override abstract class otomatis
└── app/
    ├── OpenBveAndroid.csproj      # Proyek .NET 8 Android bersih
    ├── AndroidManifest.xml        # Izin penyimpanan & mode landscape fullscreen
    ├── CrashLogger.cs             # Logger diagnostik ke Download/openbve_trace.txt
    ├── MainActivity.cs            # Launcher pemilih Rute (.csv/.rw/BVE5) & Kereta otomatis
    ├── SimulationActivity.cs      # GLSurfaceView + kontrol kamera sentuh
    ├── MasconOverlayView.cs       # HUD Speedometer, Notch, Reverser, Horn & Tuas Sentuh
    ├── Bridge/
    │   ├── OpenBveEngineBridge.cs # Bridge GL4ES, loader rute/kereta, fisika & render loop
    │   ├── AndroidHost.cs         # HostInterface (decoder tekstur Android & path resolver)
    │   ├── AndroidRenderer.cs     # BaseRenderer setup
    │   └── AndroidOptions.cs      # Konfigurasi default jarak pandang & grafis
    └── Assets/Shaders/
        ├── default.vert           # Vertex shader GLSL 1.20 siap pakai untuk GL4ES
        └── default.frag           # Fragment shader GLSL 1.20 siap pakai untuk GL4ES
```

## Cara Pakai

1. Hapus/timpa file lama di repo GitHub kamu dengan seluruh isi ZIP ini.
2. Jalankan workflow **Build OpenBVE Android APK** di tab **Actions**.
3. Unduh artifact **OpenBVE-Android-APK** lalu instal di HP Android.
4. Taruh Rute di `/storage/emulated/0/OpenBVE/Railway/Route/...` dan Kereta di `/storage/emulated/0/OpenBVE/Train/...`.
5. Buka aplikasi -> klik **1. Izin Storage** -> pilih rute & kereta -> **MULAI SIMULASI**.
