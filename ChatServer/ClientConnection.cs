using System.Net.Sockets;
using System.Text;

namespace ChatServer;

/// <summary>
/// Sunucuya bağlı tek bir istemciyi temsil eder: kim olduğu, nereden bağlandığı,
/// ondan satır okuma ve ona satır gönderme.
/// </summary>
public class ClientConnection
{
    private readonly TcpClient _tcpClient;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    // Aynı istemciye iki mesaj aynı anda yazılmaya çalışılırsa çakışır; kilit sırayla yazdırır
    private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);

    /// <summary>Kullanıcı adı (JOIN satırı gelince belirlenir).</summary>
    public string UserName { get; private set; } = string.Empty;

    /// <summary>İstemcinin IP adresi ve portu.</summary>
    public string Address { get; }

    /// <summary>Ne zaman bağlandı.</summary>
    public DateTime ConnectedAt { get; }

    /// <summary>İstemci kullanıcı adını bildirdi mi?</summary>
    public bool HasJoined => UserName.Length > 0;

    public ClientConnection(TcpClient tcpClient)
    {
        _tcpClient = tcpClient;

        NetworkStream stream = tcpClient.GetStream();
        _reader = new StreamReader(stream, Encoding.UTF8);
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };   // false: BOM yazma

        Address = tcpClient.Client.RemoteEndPoint?.ToString() ?? "bilinmiyor";
        ConnectedAt = DateTime.Now;
    }

    public void SetUserName(string userName)
    {
        UserName = userName;
    }

    /// <summary>İstemciden bir satır okur. Bağlantı kapandıysa null döner.</summary>
    public async Task<string?> ReadLineAsync()
    {
        return await _reader.ReadLineAsync();
    }

    /// <summary>İstemciye bir satır gönderir.</summary>
    public async Task SendAsync(string line)
    {
        await _sendLock.WaitAsync();
        try
        {
            await _writer.WriteLineAsync(line);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Bağlantıyı kapatır. Zaten kapalıysa hata vermez.</summary>
    public void Close()
    {
        try
        {
            _tcpClient.Close();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            // Bağlantı zaten kopmuş, yapacak bir şey yok
        }
    }

    /// <summary>Sunucudaki istemci listesinde görünecek metin.</summary>
    public override string ToString()
    {
        string name = HasJoined ? UserName : "(adsız)";
        return $"{name}  |  {Address}  |  bağlandı: {ConnectedAt:HH:mm:ss}";
    }
}