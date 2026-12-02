# REST API

Temel adres `http://localhost:5080`. Login ve refresh dışında /api çağrıları `Authorization: Bearer <accessToken>` ister. Liste sayfaları 1 tabanlıdır ve en fazla 100 kayıt döndürür.

| Yöntem ve rota | İşlem |
|---|---|
| GET /health | PostgreSQL erişilebilirliği |
| POST /api/auth/login | login ve password ile token çifti |
| POST /api/auth/refresh | refreshToken ile rotasyon |
| GET /api/auth/me | Oturum ve masaüstü özellik izinleri |
| POST /api/auth/logout | Oturum ailesini kapat |
| GET, POST /api/products | Arama, listeleme ve oluşturma |
| GET, PUT, DELETE /api/products/{id} | Detay, güncelleme ve arşivleme |
| GET, POST /api/warehouses | Erişilen depolar ve depo oluşturma |
| GET, POST /api/users | Kullanıcı listesi ve rolüyle oluşturma |
| POST /api/users/warehouse-access | userId ve warehouseId ile depo erişimi ver |
| GET /api/dashboard | Stok özeti |
| GET /api/stock | warehouseId, low, page filtreleriyle stok |
| POST /api/stock/change | operationId, productId, warehouseId, change, reason |
| POST /api/stock/transfer | operationId, productId, sourceId, destinationId, quantity, reason |
| GET, POST /api/stock/counts | Sayım geçmişi ve beklenen miktarı kontrol ederek sayım kaydı |
| GET /api/stock/movements | Depo erişimi kapsamındaki hareketler |
| GET /api/audit | Rol korumalı denetim kayıtları |
| GET /api/reports/stock.xlsx | lang ve low filtreli XLSX |
| GET /api/assistant/status | Sağlayıcı yapılandırılmış mı |
| POST /api/assistant | question ve language ile stok özeti hakkında soru |

Geçersiz girişler 400, kimliksiz istekler 401, yetkisiz işlemler 403, çakışmalar 409 döndürür. XLSX dışa aktarma üst sınırı aşılırsa 422 döner. Asistan 502 ile sağlayıcı arızasını, 503 ile yapılandırma yokluğunu bildirir. Geliştirme ortamında OpenAPI JSON `/openapi/v1.json` adresindedir.

## Satın alma ve satış

`GET /api/orders?page=1` siparişleri listeler. `POST /api/orders` isteğinde `id`, `productId`, `warehouseId`, `purchase`, `partner`, `quantity` ve `unitPrice` alanlarını gönderin. `purchase=true` alım, `false` satış anlamına gelir.

Yönetici veya Manager, `POST /api/orders/{id}/approve`, `/cancel` ve `/complete` ile durum değiştirir. Onay stok hareketi yaratmaz. Tamamlama onay gerektirir ve hareketi aynı transaction içinde yazar. Yetersiz stokta satış onaylı durumda kalır. Aynı durum çağrısının tekrarı 204 döndürür.

`GET /api/stock/forecast?productId=...&warehouseId=...&days=30&demandChange=0` görünür bir depo için tamamlanmış satışlara dayalı tahmin ve önerilen ikmal miktarını verir.

`GET /api/security/overview` yönetici ve denetçilere son 24 saatin kimlik doğrulama sayaçlarını ve son 100 kimlik doğrulama kaydını döndürür.
