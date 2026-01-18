using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.IO;
using System.Threading.Tasks;

namespace SudokuProjesi
{
    // SudokuForm sınıfı: Oyunun arayüzünü ve ana mantığını yöneten ana sınıftır. kalıtım var 
    public partial class SudokuForm : Form // kalıtım 
    {
        public interface ISudokuOyunMotoru
    {
        void GenerateSudoku(); // Üretim
        bool Solve(int[,] b, int r, int c); // Çözüm
        bool IsSafe(int[,] b, int r, int c, int n); // Kural Kontrolü
    }
        // --- DEĞİŞKENLER VE YAPILAR ---
        private Button[,] cells = new Button[9, 9];      // 9x9 boyutunda buton dizisi (Görsel hücreler)
        private int[,] solution = new int[9, 9];       // Sudoku'nun tam çözülmüş hali (Arka planda kontrol için)
        private int[,] puzzle = new int[9, 9];         // Oyunun o anki durumu (Kullanıcının gördüğü sayılar)
        private List<int>[,] notes = new List<int>[9, 9]; // Her hücre için tutulan notlar listesi
        private Stack<Hamle> hamleGecmisi = new Stack<Hamle>(); // Geri al özelliği için yapılan hamlelerin tutulduğu yığın
        private bool isProcessing = false;             // Aynı anda birden fazla işlem yapılmasını engelleyen kilit mekanizması

        private Button selectedCell = null;            // O an tıklanmış/seçilmiş olan hücre butonu
        private Random rnd = new Random();             // Rastgele sayı üretici (Bulmaca oluştururken kullanılır)
        private int canHakki = 3;                      // Oyuncunun kalan hata yapma hakkı . kapsülleme 
        private int ipucuHakki = 1;                    // Oyuncunun kalan ipucu kullanma hakkı
        private int dogruHamleSayaci = 0;              // İpucu kazanmak için gereken doğru hamle takibi
        private int gecenSure = 0;                     // Oyun süresini tutan saniye cinsinden değişken
        private bool notModuAcik = false;              // Not yazma modunun aktif olup olmadığını belirler
        private string secilenZorluk = "Orta";         // Oyunun zorluk seviyesi
        private Timer oyunTimer = new Timer();          // Süreyi ilerleten zamanlayıcı nesnesi
        private string skorDosyasi = "skorlar.txt";    // Skorların kaydedildiği metin dosyası yolu

        // --- RENK TANIMLAMALARI (Tema) ---
        private Color anaYesil = Color.FromArgb(46, 139, 87);          // Ana tema yeşili
        private Color acikArkaplan = Color.FromArgb(245, 250, 245);    // Formun genel arka planı
        private Color notModuArkaplan = Color.FromArgb(255, 253, 220); // Not modu açıkken form rengi
        private Color vurguYesili = Color.FromArgb(210, 235, 210);      // Seçili hücrenin satır/sütun vurgusu
        private Color ayniSayiYesili = Color.FromArgb(160, 210, 160);   // Tablodaki aynı sayıların vurgusu
        private Color seciliHucraRengi = Color.FromArgb(34, 94, 60);    // Tam olarak seçilen hücrenin rengi
        private Color notModuSeciliRenk = Color.FromArgb(255, 140, 0);  // Not modunda seçili hücrenin rengi
        private Color catismaRengi = Color.FromArgb(255, 200, 200);      // Sudoku kurallarına uymayan hata rengi
        private Color sabitSayiRengi = Color.Black;                     // Oyun başında gelen değişmez sayıların rengi
        private Color kullaniciSayiRengi = Color.MidnightBlue;          // Kullanıcının girdiği doğru sayıların rengi

        // Arayüz elemanları (Can, Süre, İpucu etiketleri)
        private Label lblCan, lblSure, lblIpucu;
        private int[] remaining = new int[10];                          // Hangi rakamdan kaç tane kaldığını tutan dizi
        private Label[] numCounts = new Label[10];                      // Kalan rakam adetlerini gösteren etiketler
        private Panel[] numContainers = new Panel[10];                  // Alttaki sayı butonlarının panelleri
        private CheckBox chkNot;                                        // Not modunu açıp kapatan buton/kutu

        // Form Yapıcısı (Constructor): Form ilk açıldığında çalışır
        public SudokuForm()
        {
            this.Text = "Forest Sudoku Pro v2.5";
            this.Size = new Size(720, 950);
            this.BackColor = acikArkaplan;
            this.FormBorderStyle = FormBorderStyle.FixedSingle; // Pencere boyutunun değiştirilmesini engeller
            this.MaximizeBox = false; // Tam ekran butonunu kapatır
            this.StartPosition = FormStartPosition.CenterScreen; // Ekranın ortasında başlatır
            this.DoubleBuffered = true; // Grafiklerin daha akıcı görünmesini sağlar
            this.KeyPreview = true; // Formun klavye tuşlarını algılamasını sağlar
            this.KeyDown += SudokuForm_KeyDown; // Tuş basma olayını bağlar

            oyunTimer.Interval = 1000; // Zamanlayıcıyı 1 saniyeye ayarlar
            oyunTimer.Tick += OyunTimer_Tick; // Saniyede bir yapılacak işlemi bağlar

            ZorlukEkraniGoster(); // İlk açılışta zorluk seçim ekranını getirir
        }

        // Titre Metodu: Hatalı hamlelerde hücrenin sağa sola sallanma efektini yapar
        private async void Titre(Control ctrl) // POLİMORFİZİM VAR 
        {
            Point originalLoc = ctrl.Location;
            for (int i = 0; i < 4; i++)
            {
                ctrl.Location = new Point(originalLoc.X + 5, originalLoc.Y);
                await Task.Delay(30);
                ctrl.Location = new Point(originalLoc.X - 5, originalLoc.Y);
                await Task.Delay(30);
            }
            ctrl.Location = originalLoc;
        }

        // SudokuForm_KeyDown: Klavyeden girilen tuşları kontrol eder (Sayılar, N tuşu, Ctrl+Z, Ok tuşları)
        private void SudokuForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (isProcessing) return; // İşlem yapılıyorsa tuşları görmezden gel
            int sayi = -1;
            // Üst rakamlar veya Numpad rakamlarını algıla
            if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9) sayi = e.KeyCode - Keys.D0;
            else if (e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9) sayi = e.KeyCode - Keys.NumPad0;

            if (sayi != -1) { SayiGir(sayi); return; } // Sayı girilmişse metoda gönder
            if (e.KeyCode == Keys.N) { chkNot.Checked = !chkNot.Checked; return; } // N tuşu not modunu değiştirir
            if (e.Control && e.KeyCode == Keys.Z) { GeriAl(); return; } // Ctrl+Z geri alır

            // Ok tuşları ile tabloda gezinti mantığı
            if (selectedCell != null)
            {
                Point p = (Point)selectedCell.Tag;
                if (e.KeyCode == Keys.Up && p.X > 0) Cell_Click(cells[p.X - 1, p.Y], null);
                else if (e.KeyCode == Keys.Down && p.X < 8) Cell_Click(cells[p.X + 1, p.Y], null);
                else if (e.KeyCode == Keys.Left && p.Y > 0) Cell_Click(cells[p.X, p.Y - 1], null);
                else if (e.KeyCode == Keys.Right && p.Y < 8) Cell_Click(cells[p.X, p.Y + 1], null);
            }
        }

        // SayiGir: Seçili hücreye bir rakam yerleştirme işlemini yönetir
        private async void SayiGir(int sayi, bool isUndo = false)
        {
            if (isProcessing || selectedCell == null || selectedCell.AccessibleDescription == "fixed") return;
            Point p = (Point)selectedCell.Tag;

            // Hücre doluysa ve bu bir "geri al" işlemi değilse işlem yapma
            if (puzzle[p.X, p.Y] != 0 && !notModuAcik && !isUndo) return;

            isProcessing = true; // Giriş kilidini aç

            if (notModuAcik && !isUndo) // Not modu aktifse
            {
                // Güvenli değilse (aynı bölgede bu sayı varsa) not ekletme
                if (!IsSafe(puzzle, p.X, p.Y, sayi)) { Titre(selectedCell); isProcessing = false; return; }
                if (notes[p.X, p.Y].Contains(sayi)) notes[p.X, p.Y].Remove(sayi); // Varsa sil
                else notes[p.X, p.Y].Add(sayi); // Yoksa ekle
                UpdateNoteDisplay(selectedCell, p.X, p.Y);
            }
            else // Normal sayı girme modu
            {
                if (solution[p.X, p.Y] == sayi) // Girilen sayı doğruysa
                {
                    puzzle[p.X, p.Y] = sayi;
                    selectedCell.Text = sayi.ToString();
                    selectedCell.ForeColor = kullaniciSayiRengi;
                    selectedCell.Font = new Font("Segoe UI", 22, FontStyle.Bold);

                    if (!isUndo) hamleGecmisi.Push(new Hamle { Hucre = p, Sayi = sayi }); // Hamleyi kaydet
                    remaining[sayi]--; // Kalan adet sayısını düş
                    dogruHamleSayaci++;
                    // Her 5 doğru hamlede bir ipucu hakkı kazan
                    if (dogruHamleSayaci >= 5) { ipucuHakki++; dogruHamleSayaci = 0; lblIpucu.Text = "💡 İpucu: " + ipucuHakki; }

                    RefreshUI(); // Arayüzü güncelle
                    EstetikVurgula(p.X, p.Y); // Renk vurgularını yenile
                    KazanmaKontrol(); // Oyun bitti mi bak
                }
                else // Girilen sayı yanlışsa
                {
                    canHakki--;
                    lblCan.Text = "Can: " + (canHakki > 0 ? string.Concat(Enumerable.Repeat("❤️", canHakki)) : "💀");
                    selectedCell.BackColor = Color.MistyRose;
                    Titre(selectedCell); // Hücreyi salla
                    await Task.Delay(200);
                    if (canHakki <= 0) { oyunTimer.Stop(); MessageBox.Show("Can bitti!"); ZorlukEkraniGoster(); }
                    else EstetikVurgula(p.X, p.Y);
                }
            }
            isProcessing = false; // İşlem bitti, kilidi kapat
        }

        // EstetikVurgula: Seçili hücrenin satır, sütun ve aynı sayıdaki eşlerini boyar
        private void EstetikVurgula(int row, int col)
        {
            string s = cells[row, col].Text; // Seçili hücredeki rakam
            for (int r = 0; r < 9; r++)
                for (int c = 0; c < 9; c++)
                {
                    cells[r, c].BackColor = Color.White; // Önce her yeri temizle
                    if (r == row || c == col) cells[r, c].BackColor = vurguYesili; // Satır ve sütun vurgusu
                    if (s != "" && cells[r, c].Text == s && s.Length == 1) // Aynı rakamların vurgusu
                    {
                        // Çatışma kontrolü (Kural hatası varsa kırmızı yap)
                        if (r == row || c == col || (r / 3 == row / 3 && c / 3 == col / 3))
                        {
                            if (r != row || c != col) cells[r, c].BackColor = catismaRengi;
                            else cells[r, c].BackColor = ayniSayiYesili;
                        }
                        else cells[r, c].BackColor = ayniSayiYesili;
                    }
                    // Renklerin sabit/kullanıcı ayrımını yap
                    if (cells[r, c].AccessibleDescription == "fixed") cells[r, c].ForeColor = sabitSayiRengi;
                    else if (cells[r, c].Text != "" && cells[r, c].Text.Length == 1) cells[r, c].ForeColor = kullaniciSayiRengi;
                }
            // Seçili hücrenin kendi rengini boya
            selectedCell.BackColor = notModuAcik ? notModuSeciliRenk : seciliHucraRengi;
            if (selectedCell.AccessibleDescription == "fixed") selectedCell.ForeColor = Color.White;
            else selectedCell.ForeColor = notModuAcik ? Color.Black : Color.Yellow;
        }

        // ZorlukEkraniGoster: Oyunun ana menüsünü ve skor tablosunu oluşturur
        private void ZorlukEkraniGoster()
        {
            oyunTimer.Stop(); this.Controls.Clear(); this.BackColor = acikArkaplan;
            Label title = new Label { Text = "SUDOKU MASTER", Size = new Size(720, 100), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 32, FontStyle.Bold), ForeColor = anaYesil };
            this.Controls.Add(title);
            string[] z = { "Kolay", "Orta", "Zor" };
            for (int i = 0; i < 3; i++) // Zorluk butonlarını oluşturur
            {
                Button b = new Button { Text = z[i], Size = new Size(180, 45), Location = new Point(270, 120 + i * 55), FlatStyle = FlatStyle.Flat, BackColor = anaYesil, ForeColor = Color.White, Font = new Font("Segoe UI", 10, FontStyle.Bold), Cursor = Cursors.Hand };
                string lvl = z[i]; b.Click += (s, e) => { secilenZorluk = lvl; OyunHazirla(); };
                this.Controls.Add(b);
            }
            // Skorları dosyadan okur ve listeler
            ListBox lst = new ListBox { Location = new Point(160, 360), Size = new Size(400, 200), Font = new Font("Consolas", 10) };
            if (File.Exists(skorDosyasi)) lst.Items.AddRange(File.ReadAllLines(skorDosyasi).OrderBy(x => x.Split('-').Last()).Take(10).ToArray());
            this.Controls.Add(lst);
        }

        // OyunHazirla: Değişkenleri sıfırlar ve yeni bir oyun başlatır
        private void OyunHazirla() { this.Controls.Clear(); gecenSure = 0; canHakki = 3; ipucuHakki = 1; dogruHamleSayaci = 0; hamleGecmisi.Clear(); InitGameUI(); GenerateSudoku(); oyunTimer.Start(); }

        // InitGameUI: Oyun içi arayüz elemanlarını (butonlar, paneller) yerleştirir
        private void InitGameUI()
        {
            // Üst bilgi paneli etiketleri
            lblCan = new Label { Text = "Can: ❤️❤️❤️", Location = new Point(35, 15), Size = new Size(150, 25), Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Color.Crimson };
            lblSure = new Label { Text = "⏱ 00:00", Location = new Point(285, 15), Size = new Size(150, 25), Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = anaYesil, TextAlign = ContentAlignment.MiddleCenter };
            lblIpucu = new Label { Text = "💡 İpucu: 1", Location = new Point(535, 15), Size = new Size(150, 25), Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Color.DarkSlateBlue, TextAlign = ContentAlignment.TopRight };

            // Üst kontrol butonları (Menü, Geri, İpucu, Not Modu)
            Button btnM = new Button { Text = "🏠 Menü", Location = new Point(35, 50), Size = new Size(75, 30), FlatStyle = FlatStyle.Flat }; btnM.Click += (s, e) => ZorlukEkraniGoster();
            Button btnG = new Button { Text = "↶ Geri", Location = new Point(115, 50), Size = new Size(75, 30), FlatStyle = FlatStyle.Flat }; btnG.Click += (s, e) => GeriAl();
            Button btnH = new Button { Text = "💡 İpucu", Location = new Point(200, 50), Size = new Size(90, 30), FlatStyle = FlatStyle.Flat, BackColor = Color.Gold, Font = new Font("Segoe UI", 8, FontStyle.Bold) }; btnH.Click += (s, e) => IpucuKullan();
            chkNot = new CheckBox { Text = "✎ NOT MODU (N)", Appearance = Appearance.Button, Location = new Point(515, 50), Size = new Size(170, 30), FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9, FontStyle.Bold) }; chkNot.CheckedChanged += NotModuDegistir;
            this.Controls.AddRange(new Control[] { lblCan, lblSure, lblIpucu, btnM, btnG, btnH, chkNot });

            // 9x9 Sudoku Izgarasını (Panel) oluşturur
            Panel gp = new Panel { Size = new Size(650, 650), Location = new Point(35, 90), BackColor = anaYesil };
            for (int r = 0; r < 9; r++)
                for (int c = 0; c < 9; c++)
                {
                    // 3x3lük bloklar için kalın çizgi (boşluk) mantığı
                    int x = c * 72 + ((c / 3) + 1) * 2; int y = r * 72 + ((r / 3) + 1) * 2;
                    Button btn = new Button { Size = new Size(70, 70), Location = new Point(x, y), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 22, FontStyle.Bold), BackColor = Color.White, Tag = new Point(r, c) };
                    btn.FlatAppearance.BorderSize = 0; btn.Click += Cell_Click; cells[r, c] = btn; notes[r, c] = new List<int>(); gp.Controls.Add(btn);
                }
            this.Controls.Add(gp);

            // Alttaki 1-9 arası sayı seçim butonlarını oluşturur
            FlowLayoutPanel np = new FlowLayoutPanel { Location = new Point(35, 760), Size = new Size(650, 110) };
            for (int i = 1; i <= 9; i++)
            {
                Panel p = new Panel { Size = new Size(65, 90) };
                Button b = new Button { Text = i.ToString(), Size = new Size(60, 60), Font = new Font("Segoe UI", 18, FontStyle.Bold), FlatStyle = FlatStyle.Flat, BackColor = anaYesil, ForeColor = Color.White, Tag = i };
                b.Click += (s, e) => SayiGir((int)((Button)s).Tag);
                Label l = new Label { Text = "9", Size = new Size(60, 20), Location = new Point(0, 65), TextAlign = ContentAlignment.MiddleCenter };
                numCounts[i] = l; numContainers[i] = p; p.Controls.AddRange(new Control[] { b, l }); np.Controls.Add(p);
            }
            this.Controls.Add(np);
        }

        // NotModuDegistir: Not modu CheckBox'ı değiştikçe arayüz renklerini günceller
        private void NotModuDegistir(object sender, EventArgs e) { notModuAcik = chkNot.Checked; chkNot.BackColor = notModuAcik ? Color.Orange : Color.White; this.BackColor = notModuAcik ? notModuArkaplan : acikArkaplan; if (selectedCell != null) EstetikVurgula(((Point)selectedCell.Tag).X, ((Point)selectedCell.Tag).Y); }

        // IpucuKullan: Seçili hücre boşsa oraya doğru rakamı yazar
        private void IpucuKullan() { if (ipucuHakki > 0 && selectedCell != null && string.IsNullOrEmpty(selectedCell.Text)) { Point p = (Point)selectedCell.Tag; ipucuHakki--; lblIpucu.Text = "💡 İpucu: " + ipucuHakki; SayiGir(solution[p.X, p.Y]); } }

        // GeriAl: Son yapılan doğru hamleyi yığından çıkarır ve tabloyu eski haline getirir
        private void GeriAl() { if (hamleGecmisi.Count > 0) { Hamle s = hamleGecmisi.Pop(); puzzle[s.Hucre.X, s.Hucre.Y] = 0; cells[s.Hucre.X, s.Hucre.Y].Text = ""; remaining[s.Sayi]++; RefreshUI(); } }

        // UpdateNoteDisplay: Hücre içindeki küçük not rakamlarını günceller
        private void UpdateNoteDisplay(Button b, int r, int c) { b.Text = string.Join("", notes[r, c].OrderBy(x => x)); b.Font = new Font("Consolas", 9); b.ForeColor = Color.DimGray; }

        // IsSafe: Sudoku kurallarına göre bir rakamın o hücreye konulup konulamayacağını denetler
        private bool IsSafe(int[,] b, int r, int c, int n) { for (int i = 0; i < 9; i++) if (b[r, i] == n || b[i, c] == n) return false; int br = r - r % 3, bc = c - c % 3; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (b[br + i, bc + j] == n) return false; return true; }

        // KazanmaKontrol: Tablodaki tüm rakamlar bittiyse skoru kaydeder ve bitirir
        private void KazanmaKontrol() { if (remaining.Skip(1).All(x => x == 0)) { oyunTimer.Stop(); File.AppendAllLines(skorDosyasi, new[] { $"{secilenZorluk} - {lblSure.Text.Replace("⏱ ", "")}" }); MessageBox.Show("KAZANDINIZ!"); ZorlukEkraniGoster(); } }

        // Cell_Click: Bir hücreye tıklandığında onu seçili hale getirir ve vurgular . polimorfizim 
        private void Cell_Click(object sender, EventArgs e) { selectedCell = (Button)sender; EstetikVurgula(((Point)selectedCell.Tag).X, ((Point)selectedCell.Tag).Y); }

        // GenerateSudoku: Tam bir çözüm üretir ve zorluğa göre bazı hücreleri silerek bulmacayı oluşturur
        private void GenerateSudoku() { Array.Clear(solution, 0, solution.Length); Solve(solution, 0, 0); for (int i = 1; i <= 9; i++) remaining[i] = 9; int bl = secilenZorluk == "Kolay" ? 30 : secilenZorluk == "Orta" ? 45 : 60; for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) puzzle[i, j] = solution[i, j]; int s = 0; while (s < bl) { int r = rnd.Next(9), c = rnd.Next(9); if (puzzle[r, c] != 0) { puzzle[r, c] = 0; s++; } } for (int r = 0; r < 9; r++) for (int c = 0; c < 9; c++) if (puzzle[r, c] != 0) { cells[r, c].Text = puzzle[r, c].ToString(); cells[r, c].AccessibleDescription = "fixed"; cells[r, c].ForeColor = sabitSayiRengi; remaining[puzzle[r, c]]--; } else { cells[r, c].Text = ""; cells[r, c].AccessibleDescription = ""; } RefreshUI(); }

        // Solve (Backtracking): Özyinelemeli olarak Sudoku tablosunu çözen temel algoritma
        private bool Solve(int[,] b, int r, int c) { if (r == 9) return true; int nR = (c == 8) ? r + 1 : r, nC = (c + 1) % 9; if (b[r, c] != 0) return Solve(b, nR, nC); var ns = Enumerable.Range(1, 9).OrderBy(x => rnd.Next()).ToList(); foreach (int n in ns) if (IsSafe(b, r, c, n)) { b[r, c] = n; if (Solve(b, nR, nC)) return true; b[r, c] = 0; } return false; }

        // OyunTimer_Tick: Her saniye süre etiketini günceller
        private void OyunTimer_Tick(object sender, EventArgs e) { gecenSure++; TimeSpan t = TimeSpan.FromSeconds(gecenSure); lblSure.Text = string.Format("⏱ {0:D2}:{1:D2}", t.Minutes, t.Seconds); }

        // RefreshUI: Kalan rakam adetlerini ve sayı butonlarının renklerini günceller
        private void RefreshUI() { for (int i = 1; i <= 9; i++) { numCounts[i].Text = remaining[i].ToString(); numContainers[i].Visible = remaining[i] > 0; if (remaining[i] == 0) numContainers[i].BackColor = Color.Gold; else numContainers[i].BackColor = Color.Transparent; } }

        // Hamle Sınıfı: Geri al işlemi için hangi hücreye hangi sayının girildiğini paketler
        private class Hamle { public Point Hucre; public int Sayi; }
    }
}