# Inventra AI teslim raporu

## Doğrulanan sonuçlar

- .NET 10 Visual Studio solution, WPF/MVVM kaynak kodu, ASP.NET Core Minimal API, EF Core ve PostgreSQL migration'ları.
- Identity ile kullanıcı adı veya e-posta üzerinden giriş, hesap kilidi, JWT, refresh rotation, oturum iptali, altı sabit rol ve depo kapsamı. Kullanıcı oluşturma ve depo ataması API üzerinden yapılır.
- PostgreSQL üzerinde ürün arama, oluşturma, güncelleme ve arşivleme, depo oluşturma, negatif bakiyeyi engelleyen stok giriş/çıkışı, atomik iki depolu transfer ve beklenen miktar kontrolüyle anlık stok sayımı.
- API kaynaklı sayaçlar, kritik stok listesi, hareket ve sayım geçmişi, denetim kayıtları ve ClosedXML ile depo kapsamına uygun XLSX. WPF bu uç noktalara bağlanır.
- Release solution derlemesinde 0 uyarı, 0 hata. 3 birim, 6 PostgreSQL entegrasyon ve 3 API güvenlik testi geçti.
- API Release yayını `publish/api`. Windows x64 masaüstü yayını `publish/desktop/win-x64`. Dağıtım framework-dependent olduğundan Windows’ta .NET 10 Desktop Runtime gerekir.
- Docker Compose sağlık, giriş, demo, XLSX ve yeniden başlatma kontrolleri geçti. PostgreSQL yedeği yeni veritabanına geri yüklenerek ürün, depo ve hareket sayıları karşılaştırıldı.

## Kısmen tamamlanan özellikler

| Alan | Teslim edilen kapsam | Doğrulama veya eksik kapsam |
|---|---|---|
| Tahmin | PostgreSQL satış geçmişiyle ağırlıklı ortalama, tükenme süresi, ikmal önerisi ve talep senaryosu | ML.NET modeli, model karşılaştırması ve hata metrikleri bekliyor. |
| OCR | Yerel Tesseract ile Türkçe ve İngilizce metin çıkaran WPF ekranı | Windows çalışma testi, belge alanlarını ayrıştırma ve ürün tanıma bekliyor. |
| Güvenlik olayları | Giriş, kilit, refresh tekrar sayaçları ve kayıt listesi | Kural motoru, risk puanlama, olay atama ve müdahale akışları bekliyor. |
| Siparişler | Tek ürünlü satın alma ve satış, onay, iptal ve atomik stok işleme | Çok satırlı sipariş, cari ana kayıtları, kısmi teslimat ve iade bekliyor. |
| WPF | Türkçe varsayılan, İngilizce seçeneği, giriş, genel görünüm, ürünler, depolar, stok, sayım, hareket, audit, XLSX ve asistan | Linux'ta derlendi. Windows çalışma testi ve ekran görüntüleri bekliyor. Bazı tablo başlıkları iki dili birlikte gösterir. |
| Yapay zekâ | OpenAI, Gemini ve Ollama için gerçek HTTP istemcileri. Kullanıcının görebildiği toplu stok göstergeleriyle salt okunur soru-cevap. | Entegrasyon testi devre dışı sağlayıcı davranışını kapsar. Canlı sağlayıcılar, hesap/model/anahtar veya Ollama sunucusuyla doğrulanmalıdır. Tool calling, sohbet geçmişi ve işlem onayı yok. |
| Barkod ve QR | SKU'dan Code 128 veya QR PNG oluşturma | ZXing tabanlı WPF yayını derlendi. Kamera ile tarama, toplu etiket ve yazdırma akışı bekliyor. |
| Demo | 300 ürün, 15 kategori adı, 20 tedarikçi adı, beş depo ve 180 günlük zaman aralığında 1.690 hareket | Raf, marka, müşteri, satış ve satın alma verileri hazır değil. |
| Rapor ve denetim | Stok XLSX, rol kontrolü ve dışa aktarma denetimi | PDF, zamanlanmış raporlar, kriptografik denetim zinciri ve gelişmiş SOC akışları bekliyor. |
| Dağıtım | Docker Compose, PowerShell betikleri, framework-dependent API ve WPF yayını | PowerShell betikleri ve Windows kurulum paketi çalıştırma ortamında doğrulanmadı. |

## Açık kapsam

Tedarikçi ve müşteri ana kayıtları, çok satırlı siparişler ve iadeler, kademeli transfer ve onay, stok rezervasyonu, lot/seri/SKT ve maliyet yöntemleri, raf ve dijital depo haritası, SignalR bildirimleri, ML.NET, gelişmiş analitik, yapılandırılmış OCR alan çıkarımı ve görüntü tanıma, SOC kuralları, MFA ve parola sıfırlama, özel izin yönetimi, tema ve komut paleti, PDF, SQLite ve MSIX/Inno Setup.

## Teknik kararlar ve çalıştırma

Npgsql, ASP.NET Core Identity ve Serilog API'de kullanılır. İşlem kimliği, transaction ve PostgreSQL ürün kilidi stok bütünlüğünü korur. Uygulama token anahtarlarını yapılandırmadan alır. WPF uzak API erişiminde HTTPS gerektirir. Docker, SDK imajının disk kotasına sığmaması nedeniyle yerel API yayınını ASP.NET runtime imajına kopyalar. Kurulum ve test komutları `README.md`, tasarım bilgileri `ARCHITECTURE.md`, test kapsamı `TEST_REPORT.md` ve canlı sunum `DEMO_GUIDE.md` dosyalarındadır.
