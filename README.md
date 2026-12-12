# Farm Villa

**Farm Villa**, teraslı bir vadide çiftlik kurma, su mühendisliği, hayvancılık, kompost, üretim zincirleri ve adil sosyal etkileşim mekaniklerini birleştiren izometrik 3D **cozy-strategy** çiftlik simülasyonudur. **Godot 4.7.2 (.NET 8 C#)** üzerinde hem **PC (Masaüstü)** hem de **Mobil (Android / iOS)** için tasarlanmıştır.

---

## Mimari (5 Katman)

| Katman | Proje | Sorumluluk |
|--------|-------|------------|
| **Data** | `src/FarmVilla.Data` | `data/*.json` sözleşmeleri (`items`, `crops`, `animals`, `buildings`, `recipes`, `regions`, `levels`, `compost`) ve doğrulama |
| **Core** | `src/FarmVilla.Core` | Motor bağımsız saf C#: Sırt çantası/ambar taşma koruması, su ağı (yükselti/vana/pompa), mahsul büyümesi, 5 hayvan, 3 kademe kompost, üretim kuyruğu, siparişler, görevler, festival, adil liderlik ve mağaza |
| **Services** | `src/FarmVilla.Services` | Yerel kayıt/yükleme, sunucu otoriter UTC çevrimdışı uzlaştırma, tek kullanımlık ödül idempotency'si, telemetri |
| **GameClient** | `src/FarmVilla.GameClient` | Godot 4.7.2 .NET 3D izometrik diorama, Kenney `.glb` modelleri, Poly Haven CC0 PBR dokuları, Mobil Portrait + PC Landscape duyarlı HUD, dokunmatik + fare/klavye kamera |
| **Tests** | `tests/FarmVilla.Tests` | Otomatik kabul test matrisi (`30` xUnit testi) |

---

## Çalıştırma ve Test Etme

### 1. Tek Komutla Tam Doğrulama (Veri Senkronizasyonu + Derleme + Test + Godot)
```powershell
powershell -ExecutionPolicy Bypass -File "c:\FARM\scripts\build_all.ps1"
```

### 2. Derleme ve Otomatik Testler Manuel Komutları
```powershell
dotnet build "c:\FARM\FarmVilla.sln"
dotnet test "c:\FARM\tests\FarmVilla.Tests\FarmVilla.Tests.csproj"
```

### 2. PC'de Godot ile Başlatma
```powershell
$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
& "C:\Users\Yusuf Bozdal\AppData\Local\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "c:\FARM\src\FarmVilla.GameClient"
```

### 3. PC ve Mobil Dışa Aktarım (Export Presets)
`src/FarmVilla.GameClient/export_presets.cfg` dosyasında **Windows Desktop**, **Android** (`arm64-v8a`) ve **iOS** (`arm64`) hedefleri hazırdır. Godot Export Templates kurulduktan sonra:
```powershell
# Windows PC (.exe)
godot --headless --path "c:\FARM\src\FarmVilla.GameClient" --export-release "Windows Desktop" "../../export/pc/FarmVilla.exe"

# Android (.apk)
godot --headless --path "c:\FARM\src\FarmVilla.GameClient" --export-release "Android" "../../export/android/FarmVilla.apk"
```

---

## Kontroller
- **PC:** `WASD` / Ok tuşları veya Sağ/Orta fare sürükleme ile kamera; tekerlek ile yakınlaştırma; sol tık ile tarla/bina etkileşimi.
- **Mobil:** Tek parmak sürükleme ile kamera; iki parmak kıstırma ile yakınlaştırma; dokunarak tarla/bina seçimi ve otomatik alt sayfa HUD düzeni.
