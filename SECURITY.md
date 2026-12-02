# Güvenlik

ASP.NET Core Identity parola hash'leme ve hesap kilitleme sağlar. Giriş ve refresh için IP tabanlı istek sınırı vardır. JWT, imza, verici, hedef, geçerlilik süresi ve veritabanındaki aktif oturumla doğrulanır. Refresh tokenların SHA-256 özeti saklanır. Depo erişimi her stok sorgusunda ve her stok yazımında PostgreSQL'den denetlenir.

Yönetici kullanıcı yaratabilir ve depo erişimi verebilir. Yönetici ve Manager tüm depoları görebilir. Diğer roller açık depo atamasıyla erişir. Auditor ve yönetici denetim kaydını okur. Yetkili roller XLSX üretebilir ve işlem denetlenir.

Asistan sunucunun hesapladığı toplu değerleri ve kullanıcının sorusunu alır. Modelin SQL, API veya yazma aracı yoktur. Sağlayıcı anahtarları API ortamında yapılandırılır. Dış sağlayıcıya aktarılan soru ve sayıların veri politikası operatör tarafından değerlendirilmelidir.

Denetim kaydı uygulama API'si üzerinden değiştirilemez. Veritabanı yöneticisine karşı kriptografik kurcalama koruması mevcut değildir. Ayrıntılı yetki matrisi, MFA, parola sıfırlama, SOC ve üretim sertleştirmesi sonraki kapsamda.
