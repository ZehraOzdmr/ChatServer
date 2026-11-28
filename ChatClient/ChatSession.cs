using System.Net.Sockets;
using System.Text;

namespace ChatClient;

/// <summary>
/// Sohbet istemcisinin ağ katmanı: sunucuya bağlanır, mesaj gönderir, gelen satırları dinler.
/// Arayüzden bağımsızdır; arayüze olaylarla haber verir.
/// Hata kuralı: TCP bağlantısı kurulamazsa ConnectAsync hata fırlatır (SocketException, TimeoutException).
/// Bağlantı kurulduktan sonraki her kopma (sunucu kapandı, ad alınmış vb.) Disconnected olayıyla bildirilir.
/// Not: ConnectAsync arayüz iş parçacığında çağrıldığı için olaylar da orada çalışır.
/// </summary>
public class ChatSession
{
    private const int ConnectTimeoutSeconds = 5;

    private TcpClient? _tcp;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
    private string? _serverError;   // Sunucudan gelen ERR metni (varsa)

    /// <summary>Şu an sunucuya bağlı mıyız?</summary>
    public bool IsConnected { get; private set; }

    /// <summary>Bağlanırken kullanılan kullanıcı adı.</summary>
    public string UserName { get; private set; } = string.Empty;

    /// <summary>Sunucudan sistem bilgisi geldi (örn. "Ali sohbete katıldı.").</summary>
    public event Action<string>? InfoReceived;

    /// <summary>Bir kullanıcı mesaj yazdı: (kullanıcı adı, metin).</summary>
    public event Action<string, string>? MessageReceived;

    /// <summary>Bağlantı kendiliğinden koptu veya sunucu reddetti: (sebep).</summary>
    public event Action<string>? Disconnected;

    /// <summary>Kullanıcı adı kuralı: 1-20 karakter, | içermez (sunucuyla aynı kural).</summary>
    public static bool IsValidUserName(string name)
    {
        string trimmed = name.Trim();
        return trimmed.Length is >= 1 and <= 20 && !trimmed.Contains('|');
    }

    /// <summary>
    /// Sunucuya bağlanır ve JOIN gönderir. Bağlanamazsa SocketException veya TimeoutException fırlatır.
    /// </summary>
    public async Task ConnectAsync(string host, int port, string userName)
    {
        if (IsConnected)
        {
            return;
        }

        string name = userName.Trim();
        if (!IsValidUserName(name))
        {
            throw new ArgumentException("Kullanıcı adı 1-20 karakter olmalı ve | içermemeli.");
        }

        TcpClient tcp = new TcpClient();
        try
        {
            using CancellationTokenSource timeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(ConnectTimeoutSeconds));
            await tcp.ConnectAsync(host, port, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            tcp.Dispose();
            throw new TimeoutException($"Sunucuya {ConnectTimeoutSeconds} saniye içinde bağlanılamadı.");
        }
        catch
        {
            tcp.Dispose();
            throw;   // SocketException vb. çağıran tarafa gitsin
        }

        NetworkStream stream = tcp.GetStream();
        StreamReader reader = new StreamReader(stream, Encoding.UTF8);

        _tcp = tcp;
        _reader = reader;
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        _serverError = null;
        UserName = name;
        IsConnected = true;

        _ = ReceiveLoopAsync(reader);          // Arka planda dinlemeye başla
        await SendLineAsync($"JOIN|{name}");   // Sunucuya kendimizi tanıt
    }

    /// <summary>Sohbete bir mesaj gönderir. Bağlı değilsek veya metin boşsa bir şey yapmaz.</summary>
    public async Task SendMessageAsync(string text)
    {
        // Protokol satır tabanlı: mesajın içinde satır sonu olursa protokol bozulur
        string clean = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (clean.Length == 0)
        {
            return;
        }

        await SendLineAsync($"MSG|{clean}");
    }

    /// <summary>Kullanıcı kendi isteğiyle bağlantıyı keser (Disconnected olayı tetiklenmez).</summary>
    public void Disconnect()
    {
        if (!IsConnected)
        {
            return;
        }

        CloseResources();
    }

    // ---------- Gönderme ----------
    private async Task SendLineAsync(string line)
    {
        StreamWriter? writer = _writer;
        if (!IsConnected || writer == null)
        {
            return;
        }

        await _sendLock.WaitAsync();   // Aynı anda iki gönderim birbirine karışmasın
        try
        {
            await writer.WriteLineAsync(line);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            Terminate("Sunucuya veri gönderilemedi, bağlantı koptu.");
        }
        finally
        {
            _sendLock.Release();
        }
    }

    // ---------- Dinleme ----------
    private async Task ReceiveLoopAsync(StreamReader reader)
    {
        string reason = "Bağlantı koptu.";
        try
        {
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                HandleLine(line);
            }

            reason = "Sunucu bağlantıyı kapattı.";   // Satır yerine null geldi: karşı taraf kapattı
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            // Bağlantı aniden koptu ya da biz kapattık
        }

        // Eski bağlantının döngüsü, yeni kurulan bağlantıyı yanlışlıkla kapatmasın
        if (ReferenceEquals(reader, _reader))
        {
            Terminate(_serverError ?? reason);
        }
    }

    /// <summary>Sunucudan gelen bir satırı yorumlar: INFO|metin, MSG|ad|metin, ERR|metin.</summary>
    private void HandleLine(string line)
    {
        string[] parts = line.Split('|', 2);   // En fazla 2 parça: metnin içinde | olabilir
        string command = parts[0];
        string data = parts.Length > 1 ? parts[1] : string.Empty;

        switch (command)
        {
            case "INFO":
                InfoReceived?.Invoke(data);
                break;

            case "MSG":
                {
                    string[] msgParts = data.Split('|', 2);   // ad | metin
                    if (msgParts.Length == 2)
                    {
                        MessageReceived?.Invoke(msgParts[0], msgParts[1]);
                    }
                    break;
                }

            case "ERR":
                _serverError = data;   // Sunucu hemen ardından bağlantıyı kapatacak
                break;
        }
    }

    // ---------- Kapatma ----------
    /// <summary>Bağlantı kendiliğinden koptu: temizle ve arayüze haber ver (bir kez).</summary>
    private void Terminate(string reason)
    {
        if (!IsConnected)
        {
            return;   // Zaten kapatılmış
        }

        CloseResources();
        Disconnected?.Invoke(reason);
    }

    private void CloseResources()
    {
        IsConnected = false;
        _tcp?.Dispose();
        _tcp = null;
        _reader = null;
        _writer = null;
    }
}