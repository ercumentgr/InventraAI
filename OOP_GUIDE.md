# Nesne tabanlı programlama

- Kapsülleme. StockBalance.Quantity dışarıdan atanamaz. Apply metodu sıfır değişikliği, negatif bakiyeyi ve taşmayı reddeder.
- Soyutlama. StockService, IStockStore sözleşmesine ve TimeProvider'a bağımlıdır. PostgreSQL detayları EfStockStore içinde kalır.
- Çok biçimlilik. API, yapay zekâ çağrısını IInventoryAssistant üzerinden yürütür. InventoryAssistant yapılandırılmış sağlayıcıya özgü istek ve yanıt biçimini uygular.
- Kalıtım. InventoryDb, IdentityDbContext üzerinden kimlik modelini genişletir. MainViewModel, ObservableObject ile WPF değişiklik bildirimlerini alır.
- Bileşim. StockService depo sözleşmesi, saat ve domain nesnelerini bir araya getirerek stok transferinin iki tarafını işler.

Sınıf ve transfer etkileşim diyagramları docs/UML.md dosyasındadır.

```csharp
var balance = new StockBalance();
balance.Apply(10);
balance.Apply(-4);
Console.WriteLine(balance.Quantity); // 6
```

Bu örnekte negatif bakiyeye yol açan bir sonraki çağrı InventoryRuleException üretir ve mevcut miktar korunur. Aynı model API işlemleri ve demo seed tarafından kullanılır.
