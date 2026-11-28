using System.Net.Sockets;

namespace ChatServer;

public partial class Form1 : Form
{
    private readonly ChatHost _host = new ChatHost();

    // Arayüz kontrolleri (BuildUi içinde oluşturulur)
    private TextBox txtPort = null!;
    private Button btnStart = null!;
    private Button btnStop = null!;
    private Label lblStatus = null!;
    private Label lblClients = null!;
    private ListBox lstClients = null!;
    private ListBox lstLog = null!;

    public Form1()
    {
        InitializeComponent();
        BuildUi();

        // ChatHost'tan gelen olayları dinle
        _host.LogMessage += OnLogMessage;
        _host.ClientsChanged += OnClientsChanged;

        // Düğme ve pencere olayları
        btnStart.Click += btnStart_Click;
        btnStop.Click += btnStop_Click;
        FormClosing += Form1_FormClosing;

        UpdateRunningState();
    }

    /// <summary>Bütün kontrolleri oluşturup forma yerleştirir.</summary>
    private void BuildUi()
    {
        Text = "YMH219 Sohbet Sunucusu";
        ClientSize = new Size(640, 480);
        MinimumSize = new Size(520, 400);
        StartPosition = FormStartPosition.CenterScreen;

        Label lblPort = new Label { Text = "Port:", AutoSize = true, Location = new Point(12, 17) };
        txtPort = new TextBox { Text = "5000", Location = new Point(55, 13), Width = 70, MaxLength = 5 };
        btnStart = new Button { Text = "Başlat", Location = new Point(140, 11), Size = new Size(90, 28) };
        btnStop = new Button { Text = "Durdur", Location = new Point(240, 11), Size = new Size(90, 28) };
        lblStatus = new Label { AutoSize = true, Location = new Point(345, 17) };

        lblClients = new Label { Text = "Bağlı istemciler (0):", AutoSize = true, Location = new Point(12, 55) };
        lstClients = new ListBox
        {
            Location = new Point(12, 75),
            Size = new Size(616, 120),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            IntegralHeight = false
        };

        Label lblLog = new Label { Text = "Sunucu kayıtları:", AutoSize = true, Location = new Point(12, 205) };
        lstLog = new ListBox
        {
            Location = new Point(12, 225),
            Size = new Size(616, 243),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            IntegralHeight = false,
            HorizontalScrollbar = true
        };

        Controls.AddRange(new Control[]
        {
            lblPort, txtPort, btnStart, btnStop, lblStatus,
            lblClients, lstClients, lblLog, lstLog
        });
    }

    // ---------- Düğmeler ----------
    private void btnStart_Click(object? sender, EventArgs e)
    {
        // 1) Port geçerli bir sayı mı?
        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1024 || port > 65535)
        {
            MessageBox.Show("Port 1024 ile 65535 arasında bir sayı olmalı (örn. 5000).",
                "Geçersiz port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtPort.Focus();
            return;
        }

        // 2) Sunucuyu başlat; port doluysa program çökmesin, kullanıcıya söylensin
        try
        {
            _host.Start(port);
        }
        catch (SocketException ex)
        {
            MessageBox.Show(
                "Sunucu başlatılamadı. Bu port başka bir program tarafından kullanılıyor olabilir.\n\n" +
                "Başka bir port dene.\n\nDetay: " + ex.Message,
                "Başlatma hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        UpdateRunningState();
    }

    private void btnStop_Click(object? sender, EventArgs e)
    {
        _host.Stop();
        UpdateRunningState();
    }

    private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _host.Stop();   // Pencere kapanırken bağlantıları temiz kapat
    }

    // ---------- ChatHost olayları ----------
    private void OnLogMessage(string text)
    {
        lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {text}");
        lstLog.TopIndex = lstLog.Items.Count - 1;   // Hep en son satırı göster
    }

    private void OnClientsChanged()
    {
        lstClients.Items.Clear();
        foreach (ClientConnection client in _host.Clients)
        {
            lstClients.Items.Add(client.ToString());
        }

        lblClients.Text = $"Bağlı istemciler ({_host.Clients.Count}):";
    }

    // ---------- Görünüm ----------
    /// <summary>Sunucunun çalışıp çalışmadığına göre düğmeleri ve durum yazısını ayarlar.</summary>
    private void UpdateRunningState()
    {
        bool running = _host.IsRunning;

        btnStart.Enabled = !running;
        txtPort.Enabled = !running;
        btnStop.Enabled = running;

        lblStatus.Text = running ? $"Çalışıyor (port {txtPort.Text.Trim()})" : "Durduruldu";
        lblStatus.ForeColor = running ? Color.DarkGreen : Color.Firebrick;
    }
}