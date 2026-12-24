<div align="center">

# 🌾 Farm Villa — İzometrik 3D Çiftlik ve Su Mühendisliği Simülasyonu

**Teraslı bir vadide çiftlik kurma, su mühendisliği, hayvancılık, kompost, üretim zincirleri ve adil sosyal etkileşim mekaniklerini birleştiren izometrik 3D cozy-strategy çiftlik simülasyonu. Godot 4 (.NET 8 C#) üzerinde PC ve Mobil için geliştirilmiştir.**

![Godot Engine](https://img.shields.io/badge/Godot_4-.NET_8-478CBF?style=flat-square&logo=godotengine&logoColor=white)
![C#](https://img.shields.io/badge/C%23-12-239120?style=flat-square&logo=csharp&logoColor=white)
![xUnit](https://img.shields.io/badge/Tests-30_xUnit-512BD4?style=flat-square&logo=dotnet&logoColor=white)

</div>

---

## 🏗️ Mimari (5 Katmanlı Temiz Mimari)

| Katman | Proje | Sorumluluk |
| :--- | :--- | :--- |
| **Data** | `src/FarmVilla.Data` | `data/*.json` veri sözleşmeleri (`items`, `crops`, `animals`, `buildings`, `recipes`, `regions`, `levels`, `compost`) ve şema doğrulama |
| **Core** | `src/FarmVilla.Core` | Motor bağımsız saf C# iş mantığı: Ambar taşma koruması, yükselti/vana/pompa tabanlı su ağı, mahsul büyümesi, hayvancılık, 3 kademeli kompost, üretim kuyruğu, siparişler ve festival sistemi |
| **Services** | `src/FarmVilla.Services` | Kayıt/yükleme, UTC çevrimdışı üretim uzlaştırma, idempotent ödül doğrulaması ve telemetri |
| **GameClient** | `src/FarmVilla.GameClient` | Godot 4 .NET 3D izometrik diorama, GLB modeller, PBR dokular, Mobil (Portrait) ve PC (Landscape) duyarlı HUD |
| **Tests** | `tests/FarmVilla.Tests` | Otomatik kabul test matrisi (`30` xUnit birim ve entegrasyon testi) |

---

## 🚀 Derleme, Test ve Çalıştırma

### 1. Derleme ve Otomatik Testler
```bash
dotnet build FarmVilla.sln
dotnet test tests/FarmVilla.Tests/FarmVilla.Tests.csproj
```

### 2. Godot 4 (.NET / Mono) ile Çalıştırma
```bash
godot --path src/FarmVilla.GameClient
```

### 3. PC ve Mobil Dışa Aktarım (Export Presets)
`src/FarmVilla.GameClient/export_presets.cfg` içinde **Windows Desktop**, **Android (`arm64-v8a`)** ve **iOS (`arm64`)** hedefleri yapılandırılmıştır:
```bash
# Windows PC (.exe)
godot --headless --path src/FarmVilla.GameClient --export-release "Windows Desktop" ../../export/pc/FarmVilla.exe

# Android (.apk)
godot --headless --path src/FarmVilla.GameClient --export-release "Android" ../../export/android/FarmVilla.apk
```

---

## 🎮 Kontroller
- **PC:** `WASD` / Ok tuşları veya Sağ/Orta fare sürükleme ile kamera; fare tekerleği ile yakınlaştırma; sol tık ile tarla ve bina etkileşimi.
- **Mobil:** Tek parmak sürükleme ile kamera; iki parmak kıstırma ile yakınlaştırma; dokunarak seçim ve duyarlı alt sayfa HUD düzeni.
