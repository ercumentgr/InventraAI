using System.IO;
using System.Net;
using Microsoft.Win32;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZXing;
using ZXing.Common;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InventraAI.Contracts;

namespace InventraAI.Desktop;

internal sealed partial class MainViewModel : ObservableObject
{
    private readonly InventoryClient client = new();
    private bool english;
    private bool busy;
    private bool low;
    private string section = "Overview";
    private SessionProfile? profile;

    [ObservableProperty] private ForecastDto? forecast;
    [ObservableProperty] private SecurityOverviewDto? securityOverview;
    [ObservableProperty] private string forecastDays = "30";
    [ObservableProperty] private string demandChange = "0";
    [ObservableProperty] private string forecastResult = "";
    [ObservableProperty] private string ocrText = "";

    [ObservableProperty] private OrderDto[] orders = [];
    [ObservableProperty] private OrderDto? selectedOrder;
    [ObservableProperty] private bool purchase = true;
    [ObservableProperty] private string partner = "";
    [ObservableProperty] private string unitPrice = "";

    [ObservableProperty] private bool assistantAvailable;
    [ObservableProperty] private string question = "";
    [ObservableProperty] private string answer = "";
    [ObservableProperty] private string answerSource = "";
    [ObservableProperty] private string login = "";
    [ObservableProperty] private string status = "";
    [ObservableProperty] private string search = "";
    [ObservableProperty] private string stockSearch = "";
    [ObservableProperty] private int page = 1;
    [ObservableProperty] private string sku = "";
    [ObservableProperty] private string productName = "";
    [ObservableProperty] private string category = "";
    [ObservableProperty] private string supplier = "";
    [ObservableProperty] private string minimum = "0";
    [ObservableProperty] private string warehouseName = "";
    [ObservableProperty] private string quantity = "";
    [ObservableProperty] private string reason = "";
    [ObservableProperty] private DashboardDto? dashboard;
    [ObservableProperty] private ProductDto[] products = [];
    [ObservableProperty] private ProductDto[] stockProducts = [];
    [ObservableProperty] private WarehouseDto[] warehouses = [];
    [ObservableProperty] private StockRow[] stock = [];
    [ObservableProperty] private ProductDto? selectedProduct;
    [ObservableProperty] private ProductDto? stockProduct;
    [ObservableProperty] private WarehouseDto? source;
    [ObservableProperty] private WarehouseDto? destination;

    [ObservableProperty] private StockRow? selectedStock;
    [ObservableProperty] private string countedQuantity = "";
    [ObservableProperty] private string countReason = "";
    [ObservableProperty] private StockCountDto[] counts = [];
    [ObservableProperty] private MovementDto[] movements = [];
    [ObservableProperty] private AuditDto[] auditEntries = [];

    public string Password { private get; set; } = "";
    public bool SignedIn => profile is not null;
    public bool SignedOut => !SignedIn;
    public bool CanEditCatalog => profile?.CanEditCatalog ?? false;
    public bool CanEditStock => profile?.CanEditStock ?? false;
    public bool IsDemo => profile?.IsDemo ?? false;
    public string DemoLabel => T("Demo verileri", "Demo data");
    public bool IsAdmin => profile?.IsAdmin ?? false;
    public bool CanExport => profile?.CanExport ?? false;
    public bool CanReadAudit => profile?.CanReadAudit ?? false;
    public bool IsForecast => section == "Forecast";
    public bool IsSecurity => section == "Security";
    public bool IsOcr => section == "OCR";
    public string ForecastLabel => T("Stok tahmini", "Stock forecast");
    public string SecurityLabel => T("Güvenlik olayları", "Security events");
    public string OcrLabel => T("Belge OCR", "Document OCR");
    public string ForecastDaysLabel => T("Tahmin süresi (gün)", "Horizon (days)");
    public string DemandChangeLabel => T("Talep değişimi (%)", "Demand change (%)");
    public string CalculateLabel => T("Tahmini hesapla", "Calculate forecast");
    public string OpenImageLabel => T("Görsel aç", "Open image");
    public string EventsTodayLabel => T("Son 24 saatte", "Past 24 hours");
    public string FailedLoginsLabel => T("Başarısız giriş", "Failed logins");
    public string LockoutsLabel => T("Hesap kilidi", "Account lockouts");
    public string RefreshReuseLabel => T("Token tekrarı", "Token reuse");
    public bool IsOrders => section == "Orders";
    public string OrdersLabel => T("Siparişler", "Orders");
    public string PurchaseLabel => T("Satın alma (satış için işareti kaldırın)", "Purchase (clear for sale)");
    public string PartnerLabel => T("Tedarikçi veya müşteri", "Supplier or customer");
    public string UnitPriceLabel => T("Birim fiyat", "Unit price");
    public string ApproveLabel => T("Onayla", "Approve");
    public string CancelLabel => T("İptal et", "Cancel");
    public string CompleteLabel => T("Tamamla ve stoka işle", "Complete and post stock");
    public bool IsCounts => section == "Counts";
    public string CountsLabel => T("Stok sayımları", "Stock counts");
    public string CountedLabel => T("Sayılan adet", "Counted quantity");
    public string CountActionLabel => T("Sayımı kaydet", "Record count");
    public string CountHelpLabel => T("Sayım kaydetmek için tablodan stok satırını seçin.", "Select a stock row to record a count.");
    public bool IsMovements => section == "Movements";
    public bool IsAudit => section == "Audit";
    public string MovementsLabel => T("Stok hareketleri", "Stock movements");
    public string AuditLabel => T("Denetim kaydı", "Audit log");
    public string ExportLabel => T("Excel indir", "Download Excel");
    public bool IsOverview => section == "Overview";
    public bool IsProducts => section == "Products";
    public bool IsWarehouses => section == "Warehouses";
    public bool IsStock => section == "Stock";
    public bool IsAssistant => section == "Assistant";
    public string AssistantLabel => T("Yapay zekâ asistanı", "AI assistant");
    public string QuestionLabel => T("Stok özeti hakkında sorunuz", "Your question about the inventory summary");
    public string AskLabel => T("Sor", "Ask");
    public string PageTitle => section switch
    {
        "Products" => ProductsLabel,
        "Warehouses" => WarehousesLabel,
        "Stock" => StockLabel,
        "Assistant" => AssistantLabel,
        "Movements" => MovementsLabel,
        "Counts" => CountsLabel,
        "Orders" => OrdersLabel,
        "Forecast" => ForecastLabel,
        "Security" => SecurityLabel,
        "OCR" => OcrLabel,
        "Audit" => AuditLabel,
        _ => OverviewLabel
    };
    public string SignInLabel => T("Oturum aç", "Sign in");
    public string LoginLabel => T("Kullanıcı adı veya e-posta", "Username or email");
    public string PasswordLabel => T("Parola", "Password");
    public string LanguageLabel => english ? "Türkçe" : "English";
    public string LogoutLabel => T("Çıkış yap", "Sign out");
    public string OverviewLabel => T("Genel görünüm", "Overview");
    public string ProductsLabel => T("Ürünler", "Products");
    public string WarehousesLabel => T("Depolar", "Warehouses");
    public string StockLabel => T("Stok", "Stock");
    public string UnitsLabel => T("Toplam adet", "Total units");
    public string LowLabel => T("Kritik stok", "Low stock");
    public string StockFilterLabel => low ? LowLabel : T("Tüm stok", "All stock");
    public string RefreshLabel => T("Yenile", "Refresh");
    public string SearchLabel => T("Ara", "Search");
    public string PreviousLabel => T("Önceki", "Previous");
    public string NextLabel => T("Sonraki", "Next");
    public string NameLabel => T("Ad", "Name");
    public string CategoryLabel => T("Kategori", "Category");
    public string SupplierLabel => T("Tedarikçi", "Supplier");
    public string MinimumLabel => T("Alt sınır", "Minimum");
    public string SaveLabel => T("Kaydet", "Save");
    public string NewLabel => T("Yeni", "New");
    public string BarcodeLabel => T("Barkod PNG", "Barcode PNG");
    public string QrLabel => T("QR PNG", "QR PNG");
    public string ArchiveLabel => T("Arşivle", "Archive");
    public string SourceLabel => T("Kaynak depo", "Source warehouse");
    public string DestinationLabel => T("Hedef depo", "Destination");
    public string QuantityLabel => T("Miktar", "Quantity");
    public string ReasonLabel => T("Açıklama", "Reason");
    public string ApplyLabel => T("Stoku güncelle", "Adjust stock");
    public string TransferLabel => T("Transfer et", "Transfer");

    private string T(string tr, string en) => english ? en : tr;

    [RelayCommand]
    private void ToggleLanguage()
    {
        english = !english;
        UpdateForecastResult();
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private Task SignInAsync() => ExecuteAsync(async () =>
    {
        await client.LoginAsync(Login.Trim(), Password);
        profile = await client.GetAsync<SessionProfile>("api/auth/me");
        section = "Overview";
        OnPropertyChanged(string.Empty);
        AssistantAvailable = await client.GetAsync<bool>("api/assistant/status");
        await LoadAsync();
    });

    [RelayCommand]
    private Task SignOutAsync() => ExecuteAsync(async () =>
    {
        try { await client.LogoutAsync(); }
        finally { ResetSession(); }
    });

    [RelayCommand]
    private Task NavigateAsync(string target) => ExecuteAsync(async () =>
    {
        section = target;
        Page = 1;
        OnPropertyChanged(string.Empty);
        await LoadAsync();
    });

    [RelayCommand]
    private Task RefreshAsync() => ExecuteAsync(LoadAsync);

    [RelayCommand]
    private Task SearchProductsAsync() => ExecuteAsync(async () =>
    {
        Page = 1;
        await LoadAsync();
    });

    [RelayCommand]
    private Task SearchStockProductsAsync() => ExecuteAsync(async () =>
    {
        StockProducts = await client.GetAsync<ProductDto[]>(
            $"api/products?search={Uri.EscapeDataString(StockSearch)}");
    });

    [RelayCommand]
    private Task ShiftPageAsync(string direction) => ExecuteAsync(async () =>
    {
        var next = Math.Clamp(Page + int.Parse(direction), 1, 100_000);
        var count = section switch
        {
            "Products" => Products.Length,
            "Stock" => Stock.Length,
            "Movements" => Movements.Length,
            "Counts" => Counts.Length,
            "Orders" => Orders.Length,
            _ => AuditEntries.Length
        };
        if (next > Page && count < 100)
            return;
        Page = next;
        await LoadAsync();
    });

    [RelayCommand]
    private Task ToggleLowAsync() => ExecuteAsync(async () =>
    {
        low = !low;
        Page = 1;
        OnPropertyChanged(nameof(StockFilterLabel));
        await LoadAsync();
    });

    [RelayCommand]
    private void ClearProduct()
    {
        SelectedProduct = null;
        Sku = ProductName = Category = Supplier = "";
        Minimum = "0";
    }

    partial void OnSelectedProductChanged(ProductDto? value)
    {
        if (value is null)
            return;
        Sku = value.Sku;
        ProductName = value.Name;
        Category = value.Category;
        Supplier = value.Supplier;
        Minimum = value.Minimum.ToString();
    }

    [RelayCommand]
    private Task SaveProductAsync() => ExecuteAsync(async () =>
    {
        if (!int.TryParse(Minimum, out var min) || min < 0)
            throw new ArgumentException(T("Geçerli bir alt sınır girin.", "Enter a valid minimum."));
        var input = new ProductInput(Sku, ProductName, Category, Supplier, min);
        await client.SendAsync(SelectedProduct is { } target ? HttpMethod.Put : HttpMethod.Post,
            SelectedProduct is { } item ? $"api/products/{item.Id}" : "api/products", input);
        ClearProduct();
        await LoadAsync();
    });

    [RelayCommand]
    private Task ArchiveProductAsync() => ExecuteAsync(async () =>
    {
        var item = SelectedProduct ?? throw new ArgumentException(T("Bir ürün seçin.", "Select a product."));
        if (System.Windows.MessageBox.Show(T($"{item.Name} arşivlensin mi?", $"Archive {item.Name}?"),
            ArchiveLabel, System.Windows.MessageBoxButton.YesNo) != System.Windows.MessageBoxResult.Yes)
            return;
        await client.SendAsync(HttpMethod.Delete, $"api/products/{item.Id}");
        ClearProduct();
        await LoadAsync();
    });

    [RelayCommand]
    private Task SaveLabelAsync(string format) => ExecuteAsync(() =>
    {
        var item = SelectedProduct ?? throw new ArgumentException(T("Bir ürün seçin.", "Select a product."));
        var qr = format == "QR";
        if (!qr && item.Sku.Any(c => c is < ' ' or > '~'))
            throw new ArgumentException(T("Bu SKU için QR kod kullanın.", "Use a QR code for this SKU."));
        var dialog = new SaveFileDialog
        {
            FileName = qr ? "inventra-qr.png" : "inventra-barcode.png",
            Filter = "PNG (*.png)|*.png"
        };
        if (dialog.ShowDialog() != true)
            return Task.CompletedTask;

        var writer = new BarcodeWriterPixelData
        {
            Format = qr ? BarcodeFormat.QR_CODE : BarcodeFormat.CODE_128,
            Options = new EncodingOptions { Width = qr ? 320 : 760, Height = qr ? 320 : 170, Margin = 12 }
        };
        if (qr)
            writer.Options.Hints[EncodeHintType.CHARACTER_SET] = "UTF-8";
        var pixels = writer.Write(item.Sku);
        var image = BitmapSource.Create(pixels.Width, pixels.Height, 96, 96, PixelFormats.Bgra32, null,
            pixels.Pixels, pixels.Width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(dialog.FileName);
        encoder.Save(output);
        Status = T("Etiket kaydedildi.", "Label saved.");
        return Task.CompletedTask;
    });

    [RelayCommand]
    private Task CreateWarehouseAsync() => ExecuteAsync(async () =>
    {
        await client.SendAsync(HttpMethod.Post, "api/warehouses", new WarehouseInput(WarehouseName));
        WarehouseName = "";
        await LoadAsync();
    });

    [RelayCommand]
    private Task ChangeStockAsync() => SaveStockAsync(false);

    [RelayCommand]
    private Task TransferStockAsync() => SaveStockAsync(true);

    private Task SaveStockAsync(bool transfer) => ExecuteAsync(async () =>
    {
        if (StockProduct is null || Source is null || (transfer && Destination is null) ||
            !int.TryParse(Quantity, out var units) || units == 0 || (transfer && units < 0) ||
            string.IsNullOrWhiteSpace(Reason))
            throw new ArgumentException(T("Ürün, depo, geçerli miktar ve açıklama girin.",
                "Enter a product, warehouse, valid quantity and reason."));
        var id = Guid.NewGuid();
        if (transfer)
            await client.SendAsync(HttpMethod.Post, "api/stock/transfer",
                new StockTransfer(id, StockProduct.Id, Source.Id, Destination!.Id, units, Reason));
        else
            await client.SendAsync(HttpMethod.Post, "api/stock/change",
                new StockChange(id, StockProduct.Id, Source.Id, units, Reason));
        Quantity = Reason = "";
        await LoadAsync();
    });

    [RelayCommand]
    private Task CalculateForecastAsync() => ExecuteAsync(async () =>
    {
        if (StockProduct is null || Source is null || !int.TryParse(ForecastDays, out var days) || days is < 1 or > 90 ||
            !int.TryParse(DemandChange, out var demand) || demand is < -100 or > 300)
            throw new ArgumentException(T("Ürün ve depo seçin. Gün 1–90, talep değişimi −100 ile 300 olmalı.",
                "Select a product and warehouse. Enter 1–90 days and −100 to 300 percent."));
        Forecast = await client.GetAsync<ForecastDto>(
            $"api/stock/forecast?productId={StockProduct.Id}&warehouseId={Source.Id}&days={days}&demandChange={demand}");
    });

    partial void OnForecastChanged(ForecastDto? value) => UpdateForecastResult();

    private void UpdateForecastResult()
    {
        if (Forecast is not { } value)
        {
            ForecastResult = "";
            return;
        }
        var depletion = value.DaysUntilEmpty?.ToString() ?? "—";
        ForecastResult = T(
            $"Mevcut stok: {value.Stock}\nSon 30 gün satış: {value.RecentSales}\n{value.HorizonDays} günde beklenen satış: {value.ExpectedUnits:N2}\nTükenmeye kalan gün: {depletion}\nÖnerilen ikmal: {value.SuggestedUnits}",
            $"Current stock: {value.Stock}\nSales in past 30 days: {value.RecentSales}\nExpected sales in {value.HorizonDays} days: {value.ExpectedUnits:N2}\nDays until empty: {depletion}\nSuggested replenishment: {value.SuggestedUnits}");
        if (!value.HasSalesHistory)
            ForecastResult += T("\nTamamlanmış satış geçmişi bulunamadı.", "\nNo completed sales history was found.");
    }

    [RelayCommand]
    private Task OpenOcrAsync() => ExecuteAsync(async () =>
    {
        var dialog = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.tif;*.bmp)|*.png;*.jpg;*.jpeg;*.tif;*.bmp" };
        if (dialog.ShowDialog() != true)
            return;
        OcrText = "";
        try
        {
            OcrText = await OcrReader.ReadAsync(dialog.FileName, english ? "eng" : "tur");
            if (OcrText.Length == 0)
                Status = T("Görselde okunabilir metin bulunamadı.", "No readable text was found.");
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or TimeoutException)
        {
            Status = T("OCR çalışmadı. Tesseract ve Türkçe/İngilizce dil paketlerini kontrol edin.",
                "OCR failed. Check Tesseract and the Turkish/English language packs.");
        }
    });

    [RelayCommand]
    private Task CreateOrderAsync() => ExecuteAsync(async () =>
    {
        if (StockProduct is null || Source is null || string.IsNullOrWhiteSpace(Partner) ||
            !int.TryParse(Quantity, out var amount) || amount <= 0 ||
            !decimal.TryParse(UnitPrice, out var price) || price <= 0 || decimal.Round(price, 2) != price)
            throw new ArgumentException(T("Ürün, depo, karşı taraf, adet ve birim fiyat girin.",
                "Enter a product, warehouse, counterparty, quantity and unit price."));
        await client.SendAsync(HttpMethod.Post, "api/orders",
            new OrderInput(Guid.NewGuid(), StockProduct.Id, Source.Id, Purchase, Partner, amount, price));
        Partner = Quantity = UnitPrice = "";
        Page = 1;
        await LoadAsync();
    });

    [RelayCommand]
    private Task UpdateOrderAsync(string action) => ExecuteAsync(async () =>
    {
        var order = SelectedOrder ?? throw new ArgumentException(T("Bir sipariş seçin.", "Select an order."));
        await client.SendAsync(HttpMethod.Post, $"api/orders/{order.Id}/{action}");
        await LoadAsync();
    });

    [RelayCommand]
    private Task RecordCountAsync() => ExecuteAsync(async () =>
    {
        if (SelectedStock is not { } target || !int.TryParse(CountedQuantity, out var counted) || counted < 0 ||
            string.IsNullOrWhiteSpace(CountReason))
            throw new ArgumentException(T("Bir stok satırı, geçerli adet ve açıklama girin.",
                "Select a stock row and enter a valid count and reason."));
        await client.SendAsync(HttpMethod.Post, "api/stock/counts",
            new StockCountInput(Guid.NewGuid(), target.ProductId, target.WarehouseId, target.Quantity, counted, CountReason));
        CountedQuantity = CountReason = "";
        await LoadAsync();
        Status = T("Sayım kaydedildi.", "Count recorded.");
    });

    [RelayCommand]
    private Task AskAsync() => ExecuteAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Question) || Question.Length > 800)
            throw new ArgumentException(T("En fazla 800 karakterlik bir soru girin.", "Enter a question up to 800 characters."));
        Answer = AnswerSource = "";
        var result = await client.PostAsync<AssistantAnswer>("api/assistant",
            new AssistantQuestion(Question, english ? "en" : "tr"));
        Answer = result.Text;
        AnswerSource = $"{result.Provider} · {result.Model}";
    });

    [RelayCommand]
    private Task ExportAsync() => ExecuteAsync(async () =>
    {
        var dialog = new SaveFileDialog { FileName = "inventra-stock.xlsx", Filter = "Excel (*.xlsx)|*.xlsx" };
        if (dialog.ShowDialog() != true)
            return;
        var bytes = await client.DownloadAsync($"api/reports/stock.xlsx?lang={(english ? "en" : "tr")}&low={low.ToString().ToLowerInvariant()}");
        await File.WriteAllBytesAsync(dialog.FileName, bytes);
        Status = T("Excel raporu kaydedildi.", "Excel report saved.");
    });

    private async Task LoadAsync()
    {
        switch (section)
        {
            case "Overview":
                Dashboard = await client.GetAsync<DashboardDto>("api/dashboard");
                break;
            case "Products":
                Products = await client.GetAsync<ProductDto[]>(
                    $"api/products?page={Page}&search={Uri.EscapeDataString(Search)}");
                break;
            case "Warehouses":
                Warehouses = await client.GetAsync<WarehouseDto[]>("api/warehouses");
                break;
            case "Security":
                SecurityOverview = await client.GetAsync<SecurityOverviewDto>("api/security/overview");
                break;
            case "Forecast":
                Forecast = null;
                if (Warehouses.Length == 0)
                    Warehouses = await client.GetAsync<WarehouseDto[]>("api/warehouses");
                if (StockProducts.Length == 0)
                    StockProducts = await client.GetAsync<ProductDto[]>("api/products");
                break;
            case "Orders":
                Orders = await client.GetAsync<OrderDto[]>($"api/orders?page={Page}");
                if (Warehouses.Length == 0)
                    Warehouses = await client.GetAsync<WarehouseDto[]>("api/warehouses");
                if (StockProducts.Length == 0)
                    StockProducts = await client.GetAsync<ProductDto[]>("api/products");
                break;
            case "Counts":
                Counts = await client.GetAsync<StockCountDto[]>($"api/stock/counts?page={Page}");
                break;
            case "Movements":
                Movements = await client.GetAsync<MovementDto[]>($"api/stock/movements?page={Page}");
                break;
            case "Audit":
                AuditEntries = await client.GetAsync<AuditDto[]>($"api/audit?page={Page}");
                break;
            case "Stock":
                Stock = await client.GetAsync<StockRow[]>($"api/stock?page={Page}&low={low.ToString().ToLowerInvariant()}");
                if (CanEditStock && Warehouses.Length == 0)
                    Warehouses = await client.GetAsync<WarehouseDto[]>("api/warehouses");
                if (CanEditStock && StockProducts.Length == 0)
                    StockProducts = await client.GetAsync<ProductDto[]>("api/products");
                break;
        }
    }

    private void ResetSession()
    {
        profile = null;
        AssistantAvailable = false;
        Question = Answer = AnswerSource = "";
        Dashboard = null;
        Products = StockProducts = [];
        Warehouses = [];
        Stock = [];
        SelectedStock = null;
        CountedQuantity = CountReason = "";
        Counts = [];
        Forecast = null;
        SecurityOverview = null;
        OcrText = "";
        SelectedOrder = null;
        Orders = [];
        Partner = UnitPrice = "";
        Movements = [];
        AuditEntries = [];
        Source = Destination = null;
        StockProduct = null;
        Quantity = Reason = WarehouseName = Search = StockSearch = "";
        ClearProduct();
        OnPropertyChanged(string.Empty);
    }

    private async Task ExecuteAsync(Func<Task> action)
    {
        if (busy)
            return;
        busy = true;
        Status = "";
        try { await action(); }
        catch (ArgumentException error) { Status = error.Message; }
        catch (HttpRequestException error)
        {
            if (error.StatusCode == HttpStatusCode.Unauthorized && SignedIn)
                ResetSession();
            Status = error.StatusCode switch
            {
                HttpStatusCode.Unauthorized => T("Giriş bilgilerini kontrol edin.", "Check your credentials."),
                HttpStatusCode.Forbidden => T("Bu işlem için yetkiniz yok.", "You lack access to this action."),
                HttpStatusCode.Conflict => T("İşlem çakıştı. Verileri yenileyin.", "The operation conflicted. Refresh the data."),
                HttpStatusCode.BadRequest => T("Girdi alanlarını ve miktarı kontrol edin.", "Review input fields and quantity."),
                HttpStatusCode.TooManyRequests => T("Çok fazla istek. Bir dakika sonra deneyin.", "Too many requests. Retry in a minute."),
                _ => T("Sunucuya ulaşılamadı veya işlem başarısız oldu.", "The server is unavailable or the operation failed.")
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status = T("Dosya kaydedilemedi.", "Unable to save the file.");
        }
        catch (TaskCanceledException)
        {
            Status = T("İstek zaman aşımına uğradı. Yeniden denemeden önce kayıtları yenileyin.",
                "The request timed out. Refresh records before retrying.");
        }
        finally { busy = false; }
    }
}
