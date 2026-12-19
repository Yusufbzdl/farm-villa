# Farm Villa — Unity Geçiş Planı

## Hedef

Farm Villa'yı Godot 4.7.2 C# istemcisinden Unity 3D'ye geçirmek; mevcut çiftlik kurallarını ve kayıt verisini korurken masaüstü/mobil için sabit, güvenli alanlara uyumlu bir HUD, yerel oyuncu profili ve çiftçi kıyafet dolabı eklemek.

## Mevcut durum

- Çözüm katmanları: `FarmVilla.Data`, motor bağımsız `FarmVilla.Core`, `FarmVilla.Services`, Godot `FarmVilla.GameClient` ve xUnit testleri.
- Godot istemcisi C# ile yaklaşık 5.000 satır dünya, kamera, HUD ve oyun akışı kodu içeriyor.
- Varlık deposunda 92 GLB, 19 glTF modeli ve 100 JPG doku bulunuyor; mevcut karakter modelleri ile prosedürel kıyafet parçaları çiftçi görünümünün temelini oluşturuyor.
- Mevcut kayıt `FarmSaveData` ile sürümleniyor; temel oyun, ürün, ekonomi, su ağı, hayvan, üretim, görev ve çevrimdışı işleme testleri mevcut.
- Bu çalışma ortamında Unity komutu/editörü bulunamadı. Unity projesi ancak hedef editör kurulduktan sonra derlenip sahne ve cihaz üzerinde doğrulanabilir.

## Taşıma yaklaşımı

Godot istemcisi ile Unity istemcisini bir geçiş süresince yan yana tut. Godot çalışma kodunu erken silme. Önce oyun kurallarını ve kayıt sözleşmesini motor bağından ayır; Unity tarafı aynı çekirdek kuralları kullansın. Her aşamada oynanabilir bir Unity dilimi ve Godot ile karşılaştırılabilir sonuç elde edildiğinde sonraki aşamaya geç.

| Mevcut alan | Unity karşılığı | Taşıma notu |
|---|---|---|
| `FarmVilla.Data` JSON katalogları | `ScriptableObject` adresleyici + mevcut JSON okuyucu | JSON sözleşmesini ilk sürümde değiştirme; katalog doğrulamasını çalıştırılışta ve editör aracında kullan. |
| `FarmVilla.Core` | Unity'den bağımsız C# assembly | Godot bağımlılığı taşımadan kullan; Unity'nin desteklediği hedef framework'e geçir ve test et. |
| `FarmVilla.Services` kayıt/çevrimdışı kuralları | Unity servis adaptörleri | Kayıt dosyasını `Application.persistentDataPath` altına taşı; Godot kaydı için salt okunur, yedekli içe aktarıcı ekle. |
| `DioramaBuilder`, GLB/glTF varlıkları | URP sahnesi, prefablar ve adreslenmiş varlıklar | Model ölçeği, eksen, materyal, gölge ve mobil maliyetlerini içe aktarma kontrol listesiyle doğrula. |
| `IsometricCameraRig` | Unity Input System + Orthographic Camera rig | Fare/dokunma/klavye girdisini UI EventSystem'den ayır; UI üzerinde başlayan dokunuş kamerayı kaydırmamalı. |
| `ResponsiveHudController` | UGUI Canvas + güvenli alan yerleşimi | Üst kaynak şeridi, araç çubuğu ve alt menüyü anchor ile sabitle; referans çözünürlük, Canvas Scaler ve Safe Area kullan. |
| `FarmerCharacter` | Animator/NavMeshAgent veya hafif hedefe-yürüme denetleyicisi | Önce erişilebilir hedefe yürüme ve eylem iptali; NavMesh bake performansına göre seçilsin. |
| Sabit pembe görünüm/prosedürel kıyafet | Modüler farmer prefab + kozmetik tanımları | Kıyafeti gameplay gücünden ayrı tut; ilk set klasik, mavi tulum ve hasat festivali temaları olsun. |

## Görsel ve arayüz hedefi

- 3D izometrik çiftlik ana ekranda kalır; HUD 3D dünyaya gömülmez, Canvas'ta ekran alanına sabitlenir.
- Üst şerit seviye/XP ve altın/ambar özetini; alt araç çubuğu seç, çapala, sula, ek araçlarını gösterir. Sipariş, bölge, görev ve ayarlar panelleri bu çubuğa bağlı açılır.
- Mobilde Safe Area, büyük dokunma hedefleri ve portre/yatay düzen; PC'de daha geniş panel ve klavye/fare desteği korunur.
- Renk ve ikon yanında metin/işaret kullan; hasat hazır, su yok ve depo dolu durumları yalnız renkle anlatılmaz.
- Profil ekranı yerel çiftçi adını, seviyeyi ve görünür kıyafeti gösterir. Bir 3D önizleme kamerası yalnız profil ekranı açıkken etkinleşir.

## Aşamalar ve tamamlanma kapıları

1. **Temel ve kayıt güvenliği:** Godot'tan bağımsız core derlemesini çıkar; kayıt şema sürümünü ve eski kayıt içe aktarma/backup akışını test et. Unity proje sürümünü ve URP paketlerini kurulu editörde kilitle.
2. **Unity oynanabilir dikey dilim:** URP sahnesi, zemin, kamera, dokunma/fare seçimi, tek tarla, ekme/sulama/hasat ve kayıt yükleme. Unity editöründe sahne açılışı, Windows build ve cihaz oranı doğrulanmadan kapsamı büyütme.
3. **Dünya ve görsel varlıklar:** Vadinin bölgeleri, binalar, ürün evreleri, hayvanlar, su efektleri, mevsim/ışık. Her modelde eksen/ölçek, materyal ve mobil draw-call kontrolü.
4. **Sabit HUD ve erişim:** Anchor'lı üst/alt şerit, kayan alt panel, Safe Area, ayarlanabilir yazı boyutu, klavye kısayolları ve UI/world input önceliği.
5. **Profil ve kıyafet dolabı:** Yerel profil adı, kıyafet sahipliği/seçimi, 3D avatar önizlemesi, kayıt ve eski kayıtlar için varsayılan profil göçü. Kozmetik satın alma/ödül akışı ekonomi ve idempotency kurallarıyla bağlansın.
6. **Oyun sistemleri paritesi:** Hayvan, üretim, su ağı, siparişler, görevler, festivaller, bölgeler, dekorasyon ve çevrimdışı uzlaştırmayı sırayla taşı; her sistemde Godot test matrisiyle sonuçları karşılaştır.
7. **İçerik ve yayın kontrolleri:** Android/PC çözünürlük ve güvenli alan denemeleri; düşük/orta cihaz performansı; kayıt bozulması/geri yükleme; çevrimdışı senaryo; input, regresyon ve görsel kabul kontrolü.

## Riskler ve kararlar

- **Kayıt kaybı:** Godot kayıtları otomatik üzerine yazılmaz. Önce kaynak kopyalanır, Unity içe aktarıcısı veriyi geçici nesneye okur/doğrular, sonra atomik yazım ve `.bak` ile taşır.
- **Framework uyumu:** Core ve Services'in `net8.0` hedefi Unity tarafından doğrudan desteklenmeyebilir. Hedef framework ve `System.Text.Json` bağımlılığı Unity editöründe doğrulanmadan çözüm değiştirilmez.
- **Model aktarımı:** Unity, mevcut tüm GLB/glTF dosyalarını eklentisiz aynı biçimde içe almayabilir. Proje lisansına uygun, sürümlenmiş tek bir içe aktarma yolu seçilir; el ile yeniden modelleme gerektiren içerik erken tespit edilir.
- **Girdi çakışması:** Kamera jestleri ve tarlaya dokunma UI tıklamalarından ayrılmazsa yanlış dünya eylemi oluşabilir. Dikey dilimde EventSystem/raycast önceliği test edilir.
- **Görsel performans:** URP özellikleri ve gerçek zamanlı gölgeler mobil bütçeye göre açılır; mevcut Godot efektlerinin birebir ve maliyetsiz kopyalanacağı varsayılmaz.
- **Çevrimiçi profil:** Mevcut proje gerçek hesap/kimlik doğrulama backend'i içermiyor. İlk profil yalnız cihazdaki kayıt içindir; bulut eşitleme ayrıca servis ve güvenlik tasarımı ister.

## Kabul ölçütleri

- Unity editöründe uyarı/hata olmadan açılan ve Windows'ta çalışan oynanabilir sahne.
- Mevcut test matrisi Core/Services üzerinde başarılı; Unity giriş, HUD, avatar ve kayıt yüklemesi için ek PlayMode/Integration testleri.
- Eski Godot kaydını kayıpsız içe aktarma ve bozuk kayıt durumunda güvenli yedekten devam.
- Profil adı/kıyafeti yeniden başlatma sonrası korunuyor; kıyafet ekonomi/görev avantajı sağlamıyor.
- Portre/yatay mobil, Safe Area, PC çözünürlüğü, kamera kontrolü, etkileşim, görsel görünüm ve performans gerçek Unity çalıştırmasında doğrulanmış.

## Bu ortamda kalan blokaj

Unity editörü ve Unity komut satırı aracı bulunmadığından Unity projesi üretme/derleme, GLB içe aktarma ve ekran üzerinde görsel kabul testi burada yapılamadı. Godot istemcisi ile çekirdek testleri korunuyor; bu kapılar Unity editörü erişilebilir olunca geçilmelidir.
