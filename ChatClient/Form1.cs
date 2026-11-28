using System.Net.Sockets;

namespace ChatClient;

public partial class Form1 : Form
{
    private readonly ChatSession _session = new ChatSession();

    // Arayüz kontrolleri (BuildUi içinde oluşturulur)
    private TextBox txtHost = null!;
    private TextBox txtPort = null!;
    private TextBox txtName = null!;
    private Button btnConnect = null!;
    private Button btnDisconnect = null!;
    private Label lblStatus = null!;
    private RichTextBox rtbChat = null!;
    private TextBox txtMessage = null!;
    private Button btnSend = null!;

    public Form1()
    {
        InitializeComponent();
        BuildUi();

        // ChatSession'dan gelen olayları dinle
        _session.InfoReceived += OnInfoReceived;
        _session.MessageReceived += OnMessageReceived;
        _session.Disconnected += OnDisconnected;

        // Düğme ve pencere olayları
        btnConnect.Click += btnConnect_Click;
        btnDisconnect.Click += btnDisconnect_Click;
        btnSend.Click += btnSend_Click;
        txtMessage.KeyDown += txtMessage_KeyDown;
        FormClosing += Form1_FormClosing;

        UpdateConnectionState();
    }

    /// <summary>Bütün kontrolleri oluşturup forma yerleştirir.</summary>
    private void BuildUi()
    {
        Text = "YMH219 Sohbet İstemcisi";
        ClientSize = new Size(640, 480);
        MinimumSize = new Size(520, 400);
        StartPosition = FormStartPosition.Manual;   // Sunucu penceresiyle üst üste binmesin
        Location = new Point(40, 40);

        // Üst satır: bağlantı bilgileri
        Label lblHost = new Label { Text = "Sunucu:", AutoSize = true, Location = new Point(12, 18) };
        txtHost = new TextBox { Text = "127.0.0.1", Location = new Point(65, 14), Width = 130 };
        Label lblPort = new Label { Text = "Port:", AutoSize = true, Location = new Point(210, 18) };
        txtPort = new TextBox { Text = "5000", Location = new Point(248, 14), Width = 60, MaxLength = 5 };
        Label lblName = new Label { Text = "Kullanıcı adı:", AutoSize = true, Location = new Point(325, 18) };
        txtName = new TextBox { Location = new Point(415, 14), Width = 130, MaxLength = 20, PlaceholderText = "Takma adın" };

        // İkinci satır: düğmeler ve durum
        btnConnect = new Button { Text = "Bağlan", Location = new Point(12, 46), Size = new Size(90, 28) };
        btnDisconnect = new Button { Text = "Bağlantıyı Kes", Location = new Point(110, 46), Size = new Size(120, 28) };
        lblStatus = new Label { AutoSize = true, Location = new Point(245, 52) };

        // Sohbet alanı (salt okunur, renkli satırlar için RichTextBox)
        rtbChat = new RichTextBox
        {
            Location = new Point(12, 86),
            Size = new Size(616, 340),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            ReadOnly = true,
            BackColor = SystemColors.Window,
            DetectUrls = false
        };

        // Alt satır: mesaj yazma
        txtMessage = new TextBox
        {
            Location = new Point(12, 438),
            Width = 470,
            MaxLength = 500,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            PlaceholderText = "Mesajını yaz ve Enter'a bas"
        };
        btnSend = new Button
        {
            Text = "Mesaj Gönder",
            Location = new Point(490, 436),
            Size = new Size(138, 28),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };

        Controls.AddRange(new Control[]
        {
            lblHost, txtHost, lblPort, txtPort, lblName, txtName,
            btnConnect, btnDisconnect, lblStatus,
            rtbChat, txtMessage, btnSend
        });
    }

    // ---------- Düğmeler ----------
    private async void btnConnect_Click(object? sender, EventArgs e)
    {
        // 1) Girişleri ağa gitmeden önce kontrol et
        string host = txtHost.Text.Trim();
        if (host.Length == 0)
        {
            ShowWarning("Sunucu adresi boş olamaz (örn. 127.0.0.1).", "Eksik bilgi");
            txtHost.Focus();
            return;
        }

        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
        {
            ShowWarning("Port 1 ile 65535 arasında bir sayı olmalı (örn. 5000).", "Geçersiz port");
            txtPort.Focus();
            return;
        }

        if (!ChatSession.IsValidUserName(txtName.Text))
        {
            ShowWarning("Kullanıcı adı 1-20 karakter olmalı ve | içermemeli.", "Geçersiz kullanıcı adı");
            txtName.Focus();
            return;
        }

        // 2) Bağlanırken düğmeyi kilitle, durumu göster
        btnConnect.Enabled = false;
        lblStatus.Text = "Bağlanıyor...";
        lblStatus.ForeColor = Color.DarkOrange;

        // 3) Bağlan; olmazsa program çökmesin, kullanıcıya söylensin
        try
        {
            await _session.ConnectAsync(host, port, txtName.Text);

            if (_session.IsConnected)
            {
                AppendLine($"Sunucuya bağlanıldı ({host}:{port}).", Color.Gray);
            }
        }
        catch (SocketException ex)
        {
            MessageBox.Show(
                "Sunucuya bağlanılamadı.\n\nSunucu çalışıyor mu? Adres ve port doğru mu?\n\nDetay: " + ex.Message,
                "Bağlantı hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (TimeoutException ex)
        {
            MessageBox.Show(ex.Message + "\n\nAdres ve portu kontrol et.",
                "Zaman aşımı", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        UpdateConnectionState();
    }

    private void btnDisconnect_Click(object? sender, EventArgs e)
    {
        _session.Disconnect();
        AppendLine("Bağlantı kesildi.", Color.Gray);
        UpdateConnectionState();
    }

    private async void btnSend_Click(object? sender, EventArgs e)
    {
        string text = txtMessage.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        txtMessage.Clear();
        await _session.SendMessageAsync(text);
        txtMessage.Focus();
    }

    private void txtMessage_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;   // Enter'a basınca "ding" sesi çıkmasın
            btnSend.PerformClick();      // Mesaj Gönder düğmesine basılmış gibi çalıştır
        }
    }

    private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _session.Disconnect();   // Pencere kapanırken bağlantıyı temiz kapat
    }

    // ---------- ChatSession olayları ----------
    private void OnInfoReceived(string text)
    {
        AppendLine(text, Color.Gray);
    }

    private void OnMessageReceived(string user, string text)
    {
        bool mine = user.Equals(_session.UserName, StringComparison.OrdinalIgnoreCase);
        AppendLine($"{user}: {text}", mine ? Color.RoyalBlue : Color.Black);
    }

    private void OnDisconnected(string reason)
    {
        AppendLine($"Bağlantı sona erdi: {reason}", Color.Firebrick);
        UpdateConnectionState();
        MessageBox.Show(reason, "Bağlantı sona erdi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // ---------- Yardımcılar ----------
    /// <summary>Sohbet alanına, saat damgalı ve renkli bir satır ekler.</summary>
    private void AppendLine(string text, Color color)
    {
        rtbChat.SelectionStart = rtbChat.TextLength;
        rtbChat.SelectionLength = 0;
        rtbChat.SelectionColor = color;
        rtbChat.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
        rtbChat.SelectionColor = rtbChat.ForeColor;
        rtbChat.ScrollToCaret();   // Hep en son satırı göster
    }

    /// <summary>Bağlı olup olmadığımıza göre kontrolleri ve durum yazısını ayarlar.</summary>
    private void UpdateConnectionState()
    {
        bool connected = _session.IsConnected;

        txtHost.Enabled = !connected;
        txtPort.Enabled = !connected;
        txtName.Enabled = !connected;
        btnConnect.Enabled = !connected;
        btnDisconnect.Enabled = connected;
        txtMessage.Enabled = connected;
        btnSend.Enabled = connected;

        lblStatus.Text = connected ? $"Bağlı ({_session.UserName})" : "Bağlı değil";
        lblStatus.ForeColor = connected ? Color.DarkGreen : Color.Firebrick;

        if (connected)
        {
            txtMessage.Focus();
        }
    }

    private static void ShowWarning(string text, string title)
    {
        MessageBox.Show(text, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}