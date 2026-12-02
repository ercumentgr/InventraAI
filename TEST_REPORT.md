# Test raporu

Ortam Debian 13, .NET SDK 10.0.100 ve Docker üzerinde PostgreSQL 17.

| Paket | Geçen | Başarısız | Atlanan |
|---|---:|---:|---:|
| Birim | 3 | 0 | 0 |
| PostgreSQL entegrasyon | 6 | 0 | 0 |
| API güvenlik | 3 | 0 | 0 |
| Toplam | 12 | 0 | 0 |

Birim testleri stok alt sınırını, sıfır değişikliği ve üst sınır taşmasını denetledi. Entegrasyon testleri atomik transfer ve yinelenen işlem kimliğini, eşzamanlı çıkışta stok sınırını, güncel olmayan sayımı, XLSX üretimini ve devre dışı asistan davranışını doğruladı. Güvenlik testleri kimliksiz çağrı, depo kapsamı, rapor ve denetim yetkisi ile refresh token yeniden kullanımını doğruladı.

`dotnet build InventraAI.sln -c Release` komutu sıfır uyarı ve sıfır hatayla tamamlandı. API ve Windows x64 WPF için Release yayınları üretildi.

Windows WPF çalışma zamanı, harici yapay zekâ sağlayıcıları, PowerShell betiklerinin yürütülmesi ve tamamlanmamış modüller bu test kapsamına girmedi.

Docker Compose smoke testinde iki servis de healthy durumuna ulaştı. HTTP üzerinden sağlık, giriş, demo etiketi, özet, sayım listesi ve XLSX doğrulandı. API yeniden başlatıldığında 300 ürün, 5 depo ve 1.690 hareket değişmedi. PostgreSQL `pg_dump` ve `pg_restore` ile yeni veritabanına yükleme yapıldı ve bu üç tablo sayısı eşleşti. Bu kontrol PostgreSQL komutlarının doğrudan çalıştırılmasıyla yapıldı.

Sipariş regresyonu onay öncesi tamamlamayı, açık sipariş varken ürün arşivlemeyi, tekrar tamamlamanın stok değiştirmemesini ve yetersiz stokta satışın onaylı durumda kalmasını doğruladı. Güvenlik testi depo çalışanının sipariş listesine erişemediğini de kontrol etti.

PostgreSQL testleri satış tahmininin yalnızca tamamlanan satışı saydığını, talep senaryosunu uyguladığını, yetkisiz depo sorgusunu reddettiğini ve refresh token tekrarının güvenlik ekranının API özetine yansıdığını doğruladı. Tesseract 5 Linux üzerinde sentetik İngilizce bir görseli işledi. Windows OCR ve Türkçe dil paketi çalışma zamanı doğrulaması bekliyor.
