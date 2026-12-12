# PROJE GELİŞTİRME VE KALİTE STANDARTLARI

## 1. Genel Kural

Projede hiçbir özellik yalnızca kodunun yazılmasıyla tamamlanmış kabul edilmez.
Her özellik geliştirildikten sonra test edilmeli, doğrulanmalı ve mevcut sistemlerle uyumu kontrol edilmelidir.

## 2. Geliştirme Öncesi

Her yeni görevden önce:

1. Mevcut proje mimarisini incele.
2. İlgili dosyaları ve sınıfları kontrol et.
3. Mevcut sistemin nasıl çalıştığını öğren.
4. Bağımlılıkları belirle.
5. Etkilenecek diğer sistemleri belirle.
6. Olası riskleri listele.
7. Uygulama planı oluştur.
8. Mevcut test durumunu kaydet.

Projeyi incelemeden doğrudan kod yazmaya başlama.

## 3. Geliştirme Sırasında

1. Mevcut mimariye uygun çalış.
2. Gereksiz kod tekrarlarından kaçın.
3. Sorumlulukları doğru sınıflara ayır.
4. Veri bütünlüğünü koru.
5. Hata yönetimini uygula.
6. Güvenliği göz önünde bulundur.
7. Mevcut çalışan özellikleri bozma.
8. Kullanılmayan dosyalar oluşturma.

## 4. Her Özellik Sonrasında

Aşağıdaki kontroller zorunludur:

1. Kod derleme kontrolü.
2. Statik analiz.
3. Birim testleri.
4. Entegrasyon testleri.
5. Veri doğrulama.
6. Hata senaryoları.
7. Sınır değer testleri.
8. Görsel ve işlevsel kontrol.
9. Performans kontrolü.
10. Regresyon testleri.

Başarısız testleri gizleme veya başarısız testleri başarılı gösterecek şekilde değiştirme.

## 5. Sistemler Arası Kontrol

Yeni bir özellik diğer sistemleri etkiliyorsa:

1. Etkilenen bütün sistemleri belirle.
2. Veri akışını kontrol et.
3. Sistemler arası entegrasyonu test et.
4. Kayıt ve yükleme işlemlerini doğrula.
5. Çevrimdışı senaryoları kontrol et.
6. Önceden çalışan özellikleri yeniden test et.

## 6. Güvenlik ve Veri Bütünlüğü

- Veri kaybı ihtimalini kontrol et.
- Kayıt ve yükleme işlemlerini test et.
- Yetkisiz erişimleri engelle.
- Kullanıcı girdilerini doğrula.
- Hata durumlarında güvenli davran.
- Gerekli yedekleme mekanizmalarını doğrula.

## 7. Tamamlanma Kuralları

Bir özellik ancak aşağıdaki şartlarda tamamlanmış kabul edilir:

- Kod tamamlandı.
- Derleme başarılı.
- İlgili testler başarılı.
- Entegrasyon doğrulandı.
- Görsel kontrol yapıldı.
- Regresyon testi başarılı.
- Bilinen hatalar belgelendi.
- Dokümantasyon güncellendi.

Gerçekleştirilmemiş testleri yapılmış gibi raporlama.

## 8. Görev Sonu Raporu

Her görev sonunda şu bilgileri sun:

1. Yapılan değişiklikler.
2. Oluşturulan dosyalar.
3. Düzenlenen dosyalar.
4. Çalıştırılan testler.
5. Başarılı testler.
6. Başarısız testler.
7. Tespit edilen sorunlar.
8. Çözülemeyen sorunlar.
9. Performans ve güvenlik etkileri.
10. Sonraki geliştirme adımları.

## 9. Git ve Değişiklik Güvenliği

- Kullanıcının mevcut değişikliklerini koru.
- İzin almadan değişiklikleri silme.
- Git reset, clean veya checkout ile kullanıcının çalışmalarını yok etme.
- Önemli geliştirmelerden önce güvenli bir geri dönüş noktası oluştur.
- Tamamlanan işleri anlamlı commit'lerle kaydet.

## 10. Temel İlke

Önce incele, sonra planla, ardından geliştir, test et, doğrula ve belgele.
Hızlı kod yazmak yerine güvenilir, sürdürülebilir ve hatasız çalışan bir ürün oluşturmayı önceliklendir.
