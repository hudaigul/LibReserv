# LibReserv

LibReserv, ASP.NET Core MVC ve yerel SQL Server ile çalışan bir kütüphane koltuk rezervasyon uygulamasıdır. Okuyucu kütüphane ve salonu seçer, tarih ile saat dilimini belirler ve müsait bir koltuğu ayırtır. Yönetici salonlara koltuk ekleyebilir ve rezervasyonları inceleyebilir. Kütüphane sorumlusu ayrı bir ekrandan kütüphaneleri ve çalışma salonlarını yönetir.

Örnek kurulumda iki kütüphane, üç salon ve 36 koltuk bulunur. Salonlar ve saatler örnek veridir. Varsayılan rezervasyon penceresi bugün dahil 14 gün, saatler 09.00–19.00 arasındaki bir saatlik dilimlerdir. Uygulama saatleri Türkiye saatiyle gösterir.

## Yerel kurulum

.NET 10 SDK, varsayılan yerel SQL Server örneği ve `sqlcmd` gerekir. Aşağıdaki komutları proje klasöründe PowerShell ile çalıştırın.

```powershell
sqlcmd -S localhost -E -C -b -f 65001 -i .\Database\01-Setup.sql
dotnet run --launch-profile http
```

Tarayıcıda [LibReserv](http://localhost:5016) adresini açın. Windows kimlik doğrulaması kullanılır. Farklı bir SQL Server örneği için hem `sqlcmd -S` argümanını hem de `appsettings.json` içindeki bağlantı dizesini güncelleyin. Yerel HTTPS profili için geliştirme sertifikasını kurup `https` profilini kullanabilirsiniz.

Yeni kurulum 10 uygulama tablosu oluşturur. Kitap rezervasyonu sürümünden kalan `Books` ve `Reservations` tabloları bu şemanın parçası değildir. Önceki bir veritabanına kurulum betiğini yeniden uygulamak mevcut tabloları silmez.

## Yönetici ve kütüphane sorumlusu hesapları

Kayıt ekranından kullanacağınız hesabı oluşturun. SQL Server Management Studio’da `LIBRESERV_DB` veritabanına bağlanıp hesabın kimliğini bulun.

```sql
SELECT Id, DisplayName, Email FROM dbo.Users ORDER BY Id;
```

Aşağıdaki sorguda 0 yerine doğruladığınız kullanıcı kimliğini yazın. Kütüphaneler ekranı için `LibraryManager`, koltuk ve rezervasyon yönetimi için `Admin` rolünü seçin. Sorguyu veritabanında değişiklik yetkisi olan Windows hesabıyla çalıştırın ve yeniden giriş yapın.

```sql
DECLARE @TargetUserId int = 0;
DECLARE @TargetRole nvarchar(20) = N'LibraryManager';
UPDATE dbo.Users
SET RoleId = (SELECT Id FROM dbo.Roles WHERE Name = @TargetRole)
WHERE Id = @TargetUserId;
```

## Database First

[PLAN.md](PLAN.md) şemayı ve rezervasyon kurallarını açıklar. [01-Setup.sql](Database/01-Setup.sql) SQL Server şemasını kurar. `Data/Entities` ve `Data/LibReservContext.cs` gerçek veritabanından oluşturulmuştur. Şema değişikliklerini önce SQL Server’a uygulayın, ardından modelleri yenileyin.

```powershell
dotnet tool restore
dotnet ef dbcontext scaffold "Server=localhost;Database=LIBRESERV_DB;Integrated Security=True;TrustServerCertificate=True" Microsoft.EntityFrameworkCore.SqlServer --output-dir Data/Entities --context-dir Data --context LibReservContext --no-onconfiguring --force --table Roles --table Users --table Libraries --table StudyAreas --table Seats --table BookingHours --table SeatBookings --table AuditEventTypes --table AuditLogs --table LoginLogoutLogs
```

`dbo.CreateSeatBooking` rezervasyon penceresini ve çakışmaları denetler. İki benzersiz filtreli indeks aynı koltuğun ve aynı okuyucunun aynı zaman diliminde ikinci bir açık rezervasyon almasını engeller. `dbo.CancelSeatBooking` işlemi yalnızca rezervasyon sahibinin başlama saatinden önce yapmasına izin verir.

## Kimlik doğrulama ve yetkilendirme

- Parolalar ASP.NET Core `PasswordHasher` ile kullanıcıya özgü salt içeren PBKDF2 hash’i olarak saklanır. Oturumlar cookie kimlik doğrulamasıyla çalışır.
- İçerik sayfaları oturum gerektirir. Koltuk ve rezervasyon yönetimi Admin, rezervasyon oluşturma ve iptal Member, kütüphane ve salon yönetimi LibraryManager rolüyle sınırlıdır. Rol değişiklikleri veritabanından kontrol edilir.
- Tüm POST isteklerinde antiforgery doğrulaması uygulanır. Giriş ve kayıt POST istekleri IP bazında hız sınırlamasına tabidir.

## Kütüphane yönetimi

Kütüphane sorumlusu **Kütüphaneler** sayfasından bir kütüphaneyi ilk çalışma salonuyla birlikte ekler. **Yönet** bağlantısı kütüphane adını güncellemek ve ek salon açmak için kullanılır. Admin hesabı sonrasında yeni salonu koltuk ekleme ekranında görebilir.

## İşlem ve oturum kayıtları

- `AuditEventTypes` olay türlerini tanımlar. `AuditLogs` kayıt olma, koltuk ayırma ve iptal, koltuk ekleme, kütüphane ekleme veya yeniden adlandırma ve salon ekleme işlemlerini kullanıcı ve UTC zamanıyla kaydeder.
- `LoginLogoutLogs` uygulamanın açtığı oturumları, parola kontrolünden geçemeyen girişleri ve kullanıcının **Çıkış yap** işlemini kaydeder. Giriş ve çıkış aynı oturum kimliğiyle eşleştirilebilir. Oturum süresinin dolması veya tarayıcının kapatılması çıkış olayı oluşturmaz. Parola, çerez içeriği ve başarısız denemede yazılmış e-posta loglara alınmaz.
- **İşlem kayıtları** sayfası Admin rolüne açıktır ve her tablonun son 100 kaydını gösterir.

## JavaScript DOM, jQuery ve AJAX

Salon planı her dört ardışık koltuk numarasını bir masaya yerleştirir. Örnek salon planı koltuk numaralarından üretilir. Yeşil koltuklar müsait, kırmızı koltuklar dolu, mavi koltuklar kullanıcıya ayrılmış ve sarı koltuk onay öncesinde seçili olan yeri gösterir. Durumlar koltuk üzerinde metin olarak da görünür.

Salon, tarih veya saat değiştiğinde jQuery AJAX GET ile seçime ait plan getirilir. Okuyucu müsait koltuğu plandan seçer ve rezervasyonu onaylar. Onay düğmesi jQuery AJAX POST ile form verilerini ve antiforgery alanını gönderir. Sonuç ve güncel koltuk durumu sayfa yenilenmeden gösterilir.
