# UML

```mermaid
classDiagram
    class StockBalance {
        +Guid ProductId
        +Guid WarehouseId
        +int Quantity
        +Apply(change) int
    }
    class StockService {
        +ChangeAsync()
        +TransferAsync()
    }
    class IStockStore {
        <<interface>>
        +LoadAsync()
        +Append()
        +SaveAsync()
    }
    StockService --> IStockStore
    EfStockStore ..|> IStockStore
    EfStockStore --> InventoryDb
    InventoryDb --> StockBalance
    Product "1" -- "*" StockBalance
    Warehouse "1" -- "*" StockBalance
```

```mermaid
sequenceDiagram
    participant Desktop
    participant API
    participant StockService
    participant PostgreSQL
    Desktop->>API: POST /api/stock/transfer
    API->>PostgreSQL: JWT oturum ve iki depo yetkisi
    API->>PostgreSQL: Transaction ve ürün kilidi
    API->>StockService: TransferAsync
    StockService->>PostgreSQL: Kaynak ve hedef bakiye, hareket ve audit
    API->>PostgreSQL: Commit
    API-->>Desktop: 204
```

```mermaid
erDiagram
    PRODUCT ||--o{ STOCK_BALANCE : has
    WAREHOUSE ||--o{ STOCK_BALANCE : holds
    PRODUCT ||--o{ STOCK_MOVEMENT : records
    WAREHOUSE ||--o{ STOCK_MOVEMENT : records
    STOCK_OPERATION ||--o{ STOCK_MOVEMENT : groups
    STOCK_OPERATION ||--o| STOCK_COUNT : identifies
    WAREHOUSE ||--o{ STOCK_COUNT : records
    PRODUCT ||--o{ STOCK_COUNT : records
    IDENTITY_USER ||--o{ WAREHOUSE_ACCESS : receives
    WAREHOUSE ||--o{ WAREHOUSE_ACCESS : grants
    IDENTITY_USER ||--o{ REFRESH_SESSION : opens
```

```mermaid
flowchart LR
    Desktop["Windows WPF"] -->|REST ve JWT| API["ASP.NET Core API"]
    API --> Application["Application"]
    Application --> Domain["Domain"]
    API --> Infrastructure["Infrastructure"]
    Infrastructure -->|EF Core ve Identity| PostgreSQL["PostgreSQL"]
    Infrastructure -->|XLSX| Workbook["ClosedXML"]
    Infrastructure -->|HTTP| Model["OpenAI / Gemini / Ollama"]
```

```mermaid
flowchart LR
    Operator["Depo çalışanı"] --> View["Yetkili depo stoklarını aç"]
    Operator --> Adjust["Stok giriş, çıkış, transfer ve sayım"]
    Manager["Yönetici"] --> Adjust
    Manager --> Catalog["Ürün kataloğunu yönet"]
    Administrator["Sistem yöneticisi"] --> Users["Kullanıcı ve depo erişimi oluştur"]
    Auditor["Denetçi"] --> Audit["Denetim kaydını aç"]
```

```mermaid
flowchart TD
    Start["Transfer isteği"] --> Guard{"İki depo görünür ve ürün aktif mi?"}
    Guard -->|Hayır| Rejected["İstek reddedilir"]
    Guard -->|Evet| Lock["Ürün için transaction kilidi al"]
    Lock --> Balances{"Kaynak ve hedef bakiyeleri geçerli mi?"}
    Balances -->|Hayır| Rollback["Transaction geri alınır"]
    Balances -->|Evet| Commit["İki bakiye, hareketler ve denetim birlikte kaydedilir"]
```

```mermaid
sequenceDiagram
    participant WPF
    participant API
    participant PostgreSQL
    participant Provider
    WPF->>API: Soru + dil + erişim tokenı
    API->>PostgreSQL: Kullanıcının depo kapsamındaki toplu göstergeler
    API->>Provider: Soru + toplu göstergeler
    Provider-->>API: Metin yanıtı
    API-->>WPF: Metin, model ve sağlayıcı
```
