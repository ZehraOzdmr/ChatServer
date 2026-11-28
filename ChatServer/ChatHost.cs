using System.Net;
using System.Net.Sockets;

namespace ChatServer;

/// <summary>
/// Sohbet sunucusu: bir portu dinler, istemcileri kabul eder, mesajları herkese dağıtır.
/// Arayüzden bağımsızdır; arayüze olaylarla (LogMessage, ClientsChanged) haber verir.
/// Not: Başlatma arayüz iş parçacığında yapıldığı için tüm devam eden işler de orada çalışır,
/// bu yüzden olaylarda kontrollere doğrudan erişilebilir.
/// </summary>
public class ChatHost
{
    private CancellationTokenSource? _cts;
    private TcpListener? _listener;
    private readonly List<ClientConnection> _clients = new List<ClientConnection>();

    /// <summary>Sunucu çalışıyor mu?</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Şu an bağlı istemciler (dışarıdan sadece okunur).</summary>
    public IReadOnlyList<ClientConnection> Clients => _clients;

    /// <summary>Sunucu kayıt satırı üretti (örn. "Ali katıldı").</summary>
    public event Action<string>? LogMessage;

    /// <summary>İstemci listesi değişti (biri bağlandı, ad aldı veya ayrıldı).</summary>
    public event Action? ClientsChanged;

    /// <summary>
    /// Verilen portta dinlemeye başlar. Port kullanımdaysa SocketException fırlatır,
    /// çağıran taraf yakalayıp kullanıcıya bildirir.
    /// </summary>
    public void Start(int port)
    {
        if (IsRunning)
        {
            return;
        }

        TcpListener listener = new TcpListener(IPAddress.Any, port);
        listener.Start();   // Port doluysa burada hata verir, hiçbir şey başlamamış olur

        _listener = listener;
        _cts = new CancellationTokenSource();
        IsRunning = true;
        Log($"Sunucu başlatıldı, port {port} dinleniyor.");

        _ = AcceptLoopAsync(listener, _cts.Token);   // Arka planda istemci kabul etmeye başla
    }

    /// <summary>Dinlemeyi bırakır ve bütün bağlantıları kapatır.</summary>
    public void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        _cts?.Cancel();
        _listener?.Stop();

        foreach (ClientConnection client in _clients.ToList())
        {
            client.Close();
        }

        _clients.Clear();
        ClientsChanged?.Invoke();
        Log("Sunucu durduruldu.");
    }

    // ---------- İstemci kabul döngüsü ----------
    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient tcpClient = await listener.AcceptTcpClientAsync(token);

                ClientConnection client = new ClientConnection(tcpClient);
                _clients.Add(client);
                Log($"Yeni bağlantı: {client.Address}");
                ClientsChanged?.Invoke();

                _ = HandleClientAsync(client);   // Bu istemciyi kendi döngüsünde dinle
            }
        }
        catch (OperationCanceledException)
        {
            // Stop() çağrıldı, normal çıkış
        }
        catch (ObjectDisposedException)
        {
            // Dinleyici kapatıldı, normal çıkış
        }
        catch (SocketException ex)
        {
            if (IsRunning)
            {
                Log($"Dinleme hatası: {ex.Message}");
            }
        }
    }

    // ---------- Tek bir istemciyi dinleme ----------
    private async Task HandleClientAsync(ClientConnection client)
    {
        try
        {
            string? line;
            while ((line = await client.ReadLineAsync()) != null)
            {
                await ProcessLineAsync(client, line);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            // İstemci aniden koptu (program kapandı, ağ gitti vb.)
        }
        finally
        {
            await RemoveClientAsync(client);
        }
    }

    /// <summary>İstemciden gelen bir satırı yorumlar: JOIN|ad veya MSG|metin.</summary>
    private async Task ProcessLineAsync(ClientConnection client, string line)
    {
        string[] parts = line.Split('|', 2);
        string command = parts[0];
        string data = parts.Length > 1 ? parts[1] : string.Empty;

        if (command == "JOIN")
        {
            await HandleJoinAsync(client, data);
        }
        else if (command == "MSG" && client.HasJoined)
        {
            string text = data.Trim();
            if (text.Length == 0)
            {
                return;
            }

            Log($"{client.UserName}: {text}");
            await BroadcastAsync($"MSG|{client.UserName}|{text}");
        }
        // Tanınmayan satırlar yok sayılır
    }

    private async Task HandleJoinAsync(ClientConnection client, string requestedName)
    {
        if (client.HasJoined)
        {
            return;   // Zaten katılmış
        }

        string name = requestedName.Trim();

        if (name.Length == 0 || name.Length > 20 || name.Contains('|'))
        {
            await client.SendAsync("ERR|Geçersiz kullanıcı adı (1-20 karakter olmalı, | içeremez).");
            client.Close();
            return;
        }

        bool taken = _clients.Any(c => c.HasJoined && c.UserName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (taken)
        {
            await client.SendAsync("ERR|Bu kullanıcı adı zaten kullanılıyor.");
            client.Close();
            return;
        }

        client.SetUserName(name);
        ClientsChanged?.Invoke();
        Log($"{name} katıldı ({client.Address}).");

        await client.SendAsync($"INFO|Sohbete hoş geldin, {name}!");
        await BroadcastAsync($"INFO|{name} sohbete katıldı.", except: client);
    }

    // ---------- Yardımcılar ----------
    /// <summary>Bir satırı, katılmış bütün istemcilere gönderir (isteğe bağlı biri hariç).</summary>
    private async Task BroadcastAsync(string line, ClientConnection? except = null)
    {
        foreach (ClientConnection client in _clients.Where(c => c.HasJoined && c != except).ToList())
        {
            try
            {
                await client.SendAsync(line);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
            {
                // Bu istemciye ulaşılamadı; kopmuştur, kendi dinleme döngüsü onu listeden çıkaracak
            }
        }
    }

    /// <summary>İstemciyi listeden çıkarır ve diğerlerine haber verir.</summary>
    private async Task RemoveClientAsync(ClientConnection client)
    {
        bool removed = _clients.Remove(client);
        client.Close();

        if (!removed)
        {
            return;   // Stop() zaten temizlemiş
        }

        ClientsChanged?.Invoke();

        if (client.HasJoined)
        {
            Log($"{client.UserName} ayrıldı.");
            await BroadcastAsync($"INFO|{client.UserName} sohbetten ayrıldı.");
        }
        else
        {
            Log($"Adsız bağlantı kapandı ({client.Address}).");
        }
    }

    private void Log(string text)
    {
        LogMessage?.Invoke(text);
    }
}