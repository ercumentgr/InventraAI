# Veritabanı şeması

| Tablo | Anahtar ve ilişki |
|---|---|
| Products | Guid Id, benzersiz Sku ve arşiv bayrağı |
| Warehouses | Guid Id, benzersiz Name |
| Balances | ProductId ve WarehouseId birleşik anahtarı; ürün ve depo yabancı anahtarları, negatif bakiye kısıtı |
| Counts | İşlem kimliği birincil anahtarı ve stok operasyonuna ilişki, kayıtlı ve sayılan miktar |
| Operations | İşlem kimliği, birincil anahtar |
| Movements | OperationId ve WarehouseId birleşik anahtarı; ürün, depo ve işlem yabancı anahtarları |
| WarehouseAccess | UserId ve WarehouseId birleşik anahtarı, Identity ve depo ilişkileri |
| Audit | Guid Id, aktör, eylem, hedef ve UTC zaman damgası |
| Sessions | Refresh token özeti, Identity kullanıcı ilişkisi, aile indeksi ve sona erme |
| AspNet* | ASP.NET Core Identity kullanıcı, rol ve üyelik tabloları |

Şemanın yürütülebilir tanımı `src/InventraAI.API/Migrations` altındaki PostgreSQL migration'ıdır. Demo etkinleştirildiğinde 300 ürün, 15 kategori adı, 20 tedarikçi adı, beş depo ve 180 günlük zaman aralığında 1.690 stok hareketi üretilir.

`Orders` tablosu sipariş kimliği, ürün ve depo ilişkileri, alım/satış türü, karşı taraf adı, miktar, birim fiyat, oluşturulma zamanı ve durumu içerir. `InventoryOrders` migration'ı tabloyu ve tutar kısıtlarını ekler.
