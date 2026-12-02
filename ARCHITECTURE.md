# Mimari

API, ASP.NET Core tabanlı modüler monolit. Domain ürün, depo ve stok bakiyesi kurallarını taşır. Application stok işlemlerini depo arabirimi üzerinden yürütür. Infrastructure, EF Core ve PostgreSQL ile kalıcılığı, ClosedXML ile rapor üretimini ve sağlayıcı HTTP isteklerini üstlenir. Desktop, CommunityToolkit.Mvvm ve Contracts üzerinden API'ye bağlanır.

PostgreSQL tek çalışma profili. Ürün başına PostgreSQL transaction advisory lock, arşivleme ile stok yazımını sıralar ve yeni bakiye satırı oluşturulurken yarış koşulunu önler. Bakiye ayrıca EF eşzamanlılık belirteci taşır. Hareket, bakiye ve denetim kayıtları aynı transaction içinde kaydedilir. İşlem kimliği birincil anahtarı tekrar yazımı engeller.

Refresh session aileleri transaction advisory lock ile seri işlenir. Refresh token özeti saklanır. Eski token tekrar görülürse aile iptal edilir ve ailedeki erişim tokenları bir sonraki istekte reddedilir.

Minimal API endpoint grupları, ayrı controller sınıfları yerine kullanıldı. PostgreSQL profilinde uygulanan advisory lock nedeniyle isteğe bağlı SQLite profili kapsam dışı kaldı. XLSX ClosedXML ile üretilir. Docker Compose, SDK imajının bu ortamda disk kotasına sığmaması nedeniyle yerelde üretilmiş .NET yayınını ASP.NET runtime imajına kopyalar.

## Kimlik ve denetim akışı

Login isteğinden sonra ASP.NET Core Identity parolayı ve hesap kilidini denetler. Uygun hesaplar JWT ve rastgele refresh token alır. API her yetkili çağrıda imza, süre ve aktif aile kaydını kontrol eder. Başarılı ve başarısız girişler, kilitlenmeler ve refresh token tekrar kullanımı Audit tablosuna yazılır. Bilinen bir kullanıcıyla eşleşmeyen başarısız girişler bu tabloda tutulmaz.

## Asistan veri akışı

API, kullanıcının yetkisine göre DashboardDto üretir. Soruyu ve aynı DTO'yu yapılandırılmış sağlayıcıya iletir. Sağlayıcı hatası istemciye 502 olarak döner. Model araç çağrısı ve konuşma geçmişi kapsam dışı kaldı.
