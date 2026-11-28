# YMH219-ChatApp

TCP üzerinden çalışan, Windows Forms ile yazılmış basit bir **istemci-sunucu sohbet uygulamasıdır.** Bir sunucu ve bir istemci uygulaması vardır. Aynı bilgisayarda veya aynı yerel ağda birden fazla istemci kullanıcı adıyla bağlanıp mesajlaşabilir. Proje, "Nesne Tabanlı Programlama (YMH219)" dersi ek uygulama ödevi olarak hazırlanmıştır.

## Kullanılan Teknolojiler

- C# ve .NET, Windows Forms (masaüstü arayüz)
- `System.Net.Sockets`: `TcpListener`, `TcpClient`, `NetworkStream`
- `StreamReader` / `StreamWriter` ile satır tabanlı mesajlaşma (UTF-8)
- Asenkron programlama: `async` / `await`, `CancellationToken`, `SemaphoreSlim`
- Harici NuGet paketi kullanılmamıştır
- Geliştirme ortamı: Visual Studio, sürüm kontrolü: Git / GitHub

## Kurulum ve Çalıştırma

1. Depoyu klonla veya ZIP olarak indirip aç.
2. `ChatServer.slnx` dosyasını Visual Studio ile aç. Çözümde iki proje vardır: `ChatServer` ve `ChatClient`.
3. `F5` ile çalıştır (başlangıç projesi `ChatServer`'dır). Sunucu penceresinde **Başlat**'a bas (varsayılan port: 5000).
4. İstemci açmak için Çözüm Gezgini'nde `ChatClient` projesine sağ tıkla, yeni bir örnek başlat (Debug, Start New Instance).
5. İstemci penceresinde kullanıcı adını yaz ve **Bağlan**'a bas. Birden fazla istemci için aynı adımı farklı kullanıcı adlarıyla tekrarla.
6. Başka bir bilgisayardan bağlanmak için istemcideki **Sunucu** kutusuna sunucunun IP adresini yaz. İlk çalıştırmada Windows Güvenlik Duvarı sorarsa erişime izin ver.

## Temel Özellikler

- Kullanıcı adıyla bağlanma (1-20 karakter, aynı ad ikinci kez kullanılamaz)
- **Bağlan**, **Mesaj Gönder** ve **Bağlantıyı Kes** işlevleri
- Gönderilen ve alınan mesajlar saat bilgisiyle ve renkli gösterilir
- Birden fazla istemci aynı sohbet odasında yazışabilir
- Sunucu tarafında bağlı istemcilerin adı, adresi ve bağlanma saati listelenir, sunucu olayları kayıt listesine yazılır
- Hata yönetimi: sunucu kapalı, yanlış port, zaman aşımı, ani kopma ve kullanılan kullanıcı adı gibi durumlarda uygulama kapanmaz, kullanıcı bilgilendirilir

### Sınıf yapısı

| Sınıf | Görev |
|---|---|
| `ChatHost` (sunucu) | Portu dinler, istemcileri kabul eder, mesajları herkese dağıtır |
| `ClientConnection` (sunucu) | Tek bir istemci bağlantısını sarar (okuma, yazma, kapatma) |
| `ChatSession` (istemci) | Sunucuya bağlanır, mesaj gönderir, gelen satırları dinler |
| `Form1` (sunucu ve istemci) | Arayüz; mantık sınıflarının olaylarını dinler |

### Mesaj protokolü

Her mesaj tek bir satırdır ve `|` ile ayrılır:

- İstemciden sunucuya: `JOIN|ad`, `MSG|metin`
- Sunucudan istemciye: `INFO|metin`, `MSG|ad|metin`, `ERR|metin`

## Ekran Görüntüleri

**Sunucu ve iki istemci aynı anda sohbet ederken:**

<img width="1315" height="917" alt="Ekran görüntüsü 2026-11-28 130759" src="https://github.com/user-attachments/assets/95450166-26c1-44eb-9e6f-e81d0812733d" />


**Sunucu durdurulunca istemcilerin bilgilendirilmesi:**

<img width="1393" height="975" alt="Ekran görüntüsü 2026-11-28 131440" src="https://github.com/user-attachments/assets/380a8d1d-34a9-45b9-a735-f55f37fea01f" />


## Bilinen Sınırlamalar / Geliştirme Notları

- Mesajlar şifrelenmez (TLS yoktur), uygulama yerel ağ ve ders ortamı için tasarlanmıştır.
- Tek bir ortak sohbet odası vardır, özel mesaj yoktur.
- Mesaj geçmişi dosyaya kaydedilmez.
- Bağlantı koparsa otomatik yeniden bağlanma yoktur, kullanıcı **Bağlan**'a tekrar basmalıdır.
- Başka bir bilgisayardan bağlanmak için güvenlik duvarında portun açık olması gerekir.
- Olası geliştirmeler: özel mesaj, oda desteği, mesaj geçmişinin dosyaya kaydı, şifreli bağlantı.

## Öğrenci Bilgileri

- **Ad Soyad:** Zehra Özdemir
- **Öğrenci No:** 250541082
- **Ders:** Nesne Tabanlı Programlama (YMH219)
