# LibReserv koltuk rezervasyonu planı

1. SQL Server’da kütüphane, salon, koltuk, açık saat ve rezervasyon tablolarını oluştur.
2. Mevcut şemadan EF Core modellerini ve `DbContext` sınıfını üret.
3. Okuyucuya kütüphane, salon, tarih ve saat seçimi ile rezervasyon ve iptal ekranlarını sun.
4. Yöneticiye salonlara koltuk ekleme ve rezervasyonları inceleme yetkisi ver. Kütüphane sorumlusu için kütüphane ve salon yönetimine ayrılmış bir ekran oluştur.
5. jQuery ve AJAX ile koltuk listesini yenile. SQL Server üzerinde yetki, iptal, tarih ve çakışma kontrollerini doğrula.

## Veritabanı tasarımı

| Tablo | Alanlar ve ilişkiler |
| --- | --- |
| Roles | Id (PK), Name (benzersiz). Member, Admin ve LibraryManager rolleri. |
| Users | Id (PK), RoleId (FK), DisplayName, Email, NormalizedEmail (benzersiz), PasswordHash, CreatedAt. |
| Libraries | Id (PK), Name (benzersiz). |
| StudyAreas | Id (PK), LibraryId (FK), Name. Salon adı kütüphane içinde benzersiz. |
| Seats | Id (PK), StudyAreaId (FK), Number. Koltuk numarası salon içinde benzersiz. |
| BookingHours | StartHour (PK). Her saat bir saatlik rezervasyon dilimini temsil eder. |
| SeatBookings | Id (PK), UserId (FK), SeatId (FK), BookingDate, StartHour (FK), CreatedAt, CancelledAt. |
| AuditEventTypes | Id (PK), Code (benzersiz), Label. Uygulama işlemlerinin türleri. |
| AuditLogs | Id (PK), UserId (FK), EventTypeId (FK), Target, OccurredAt. Tamamlanan uygulama işlemleri. |
| LoginLogoutLogs | Id (PK), UserId (isteğe bağlı FK), EventCode, SessionId, OccurredAt. Başarılı giriş, başarısız giriş ve açık çıkış olayları. |

## Rezervasyon kuralları

- Varsayılan saatler 09.00–19.00 arasındaki bir saatlik dilimlerdir. Bugün dahil 14 günlük pencere kullanılır. Saatler Türkiye saatidir.
- Başlamış bir dilim için rezervasyon oluşturulamaz. Okuyucu kendi rezervasyonunu başlangıç saatinden önce iptal edebilir.
- Aynı koltuk, tarih ve saat için tek iptal edilmemiş kayıt tutulur. Aynı okuyucu, aynı tarih ve saatte farklı bir salonda da olsa ikinci bir koltuk ayırtamaz. Bu iki kural filtreli benzersiz indekslerle ve rezervasyon prosedürüyle uygulanır.
- İptal kaydı geçmişte tutulur ve ilgili koltuk tekrar ayırtılabilir. Süre sonunda kayıt geçmişte görünmeye devam eder.
