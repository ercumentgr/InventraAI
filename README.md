# Inventra AI

.NET 10 ve PostgreSQL tabanlı envanter yönetimi. Windows WPF istemcisi REST API üzerinden çalışır. Türkçe varsayılandır, İngilizce arayüz seçilebilir.

## Kurulum

1. Docker Desktop veya Docker Compose kurun. WPF için Windows ve .NET 10 Desktop Runtime gerekir. Kaynak koddan derlemede .NET 10 SDK da gerekir.
2. `.env.example` dosyasını `.env` olarak kopyalayın. Bağımsız rastgele veritabanı ve JWT anahtarları, yönetici e-postası ve güçlü bir parola girin. JWT anahtarı en az 32 bayt olmalıdır. Demo kurulumu için `INVENTRA_DEMO_SEED=true` kullanın.
3. Kaynak koddan API’yi yayınlayın ve konteynerleri başlatın. Yayın içeren paketi kullanıyorsanız ilk komutu atlayabilirsiniz.

   ```sh
   dotnet publish src/InventraAI.API -c Release -o publish/api /p:UseAppHost=false /p:InventraRuntimePublish=true
   docker compose up -d --build
   curl --fail http://localhost:5080/health
   ```

4. Windows’ta `publish/desktop/win-x64/InventraAI.Desktop.exe` dosyasını açın veya aşağıdaki komutla istemciyi başlatın. Yönetici bilgileri `.env` dosyasındaki değerlerdir.

   ```powershell
   dotnet run --project src/InventraAI.Desktop
   ```

Yerel varsayılan API adresi `http://localhost:5080`. Farklı adres için istemciyi başlatmadan önce `INVENTRA_API_URL` ortam değişkenini ayarlayın. Yerel makine dışındaki API adresi HTTPS gerektirir. Compose yerel demo için loopback üzerinde yayın yapar.

API ilk çalıştırmada migration, roller ve isteğe bağlı yönetici hesabını oluşturur. Bootstrap hesabı oluşturulduktan sonra `.env` içindeki bootstrap parolasını kaldırıp API konteynerini yeniden oluşturabilirsiniz. Var olan hesabın parolası bootstrap ayarıyla değişmez.

## Yapay zekâ

`INVENTRA_AI_PROVIDER` alanına `OpenAI`, `Gemini` veya `Ollama` yazın, hesabınızda veya sunucunuzda mevcut bir modeli seçin. Bulut sağlayıcıları API anahtarı ister. Ollama için modelin yüklü, `INVENTRA_OLLAMA_URL` adresinin API konteynerinden erişilebilir olması gerekir. Yapılandırılan sağlayıcı, kullanıcının görebildiği depo sayılarını, stok toplamını, kritik stok kalemi sayısını ve ortak ürün sayısını soruyla birlikte işler. Bulut sağlayıcısına gönderilen sorulara gizli bilgi koymayın.

Detaylar proje kökünde `FINAL_REPORT.md`, `ARCHITECTURE.md`, `API_DOCUMENTATION.md`, `DEMO_GUIDE.md` ve `TEST_REPORT.md` dosyalarındadır.

## Uygulanan özellikler ve testler

Katalog arama ve arşivleme, depo erişimi, giriş ve çıkış, atomik transfer, güncel bakiye kontrolüyle sayım, hareket geçmişi, kritik stok listesi, denetim kaydı, XLSX raporu ve SKU bazlı barkod/QR PNG oluşturma kullanılabilir. İsteğe bağlı demo kaydı 300 ürün, 15 kategori adı, 20 tedarikçi adı, beş depo ve 1.690 hareket ekler.

```powershell
./scripts/setup.ps1
./scripts/start.ps1 -Desktop
./scripts/run-tests.ps1 -UnitOnly
```

Tam test paketi için `INVENTRA_TEST_DB` değişkeni, CREATEDB yetkisi olan bir PostgreSQL test sunucusuna bağlanmalıdır. Testler kendi veritabanlarını oluşturur ve kaldırır.

`./scripts/backup.ps1 -OutputPath inventra.dump` çalışır durumdaki Compose PostgreSQL veritabanının yedeğini alır. `./scripts/restore.ps1 -InputPath inventra.dump -NewDatabase inventra_restore_trial` yedeği yeni bir veritabanına yükler. Çalışan API’nin hedefi değişmez.

WPF ekran görüntüsü ve çalışma zamanı testi Windows ortamı gerektirir. Geri kalan modüllerin durumu `FINAL_REPORT.md` dosyasındadır.

## Satın alma ve satış

WPF’de **Siparişler** ekranından tek ürünlü alım veya satış siparişi oluşturup onaylayabilir, iptal edebilir veya tamamlayabilirsiniz. Tamamlanan alım stok ekler. Tamamlanan satış stok düşer. Bu ekran yönetici ve Manager rollerine açıktır.

## Tahmin, OCR ve güvenlik

- **Stok tahmini** ürün ve depo için tamamlanmış satışları kullanır. Son 30 güne %70, önceki 30 güne %30 ağırlık verir. 1–90 günlük görünüm ve talep değişimi senaryosu girilebilir.
- **Belge OCR** bilgisayardaki Tesseract ile görselden metin çıkarır. Tesseract 5 ile `tur` ve `eng` dil verilerini kurun. Tesseract PATH üzerinde bulunmuyorsa `INVENTRA_TESSERACT` değişkenine yürütülebilir dosyanın tam yolunu yazın. Görsel bilgisayarda işlenir.
- **Güvenlik olayları** yönetici ve denetçi rollerine son 24 saatin kimlik doğrulama sayaçlarını ve son 100 kimlik doğrulama olayını gösterir.
