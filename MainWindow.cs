using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace KOnClicker;

public class SaveData
{
    public long Score { get; set; }
    public int ClickLevel { get; set; } = 1;
    public int AutoLevel { get; set; } = 0;
    public string SkinFolder { get; set; } = "Yui";
    public bool SoundOn { get; set; } = true;
}

public class Skin
{
    public string Folder { get; init; } = "";
    public string Title { get; init; } = "";
    public string? ImagePath { get; init; }
}

public class MainWindow : Window
{
    // ---------- пути ----------
    // Скины и звуки лежат рядом с программой, сохранение — в профиле пользователя
    private readonly string skinsDir = Path.Combine(AppContext.BaseDirectory, "Skins");
    private readonly string soundsDir = Path.Combine(AppContext.BaseDirectory, "Sounds");
    private readonly string savePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "KOnClicker", "save.json");

    private static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".webp" };

    // Персонажи K-On! (папки в Skins). Любые другие папки тоже подхватятся.
    private static readonly (string Folder, string Title)[] KnownCharacters =
    {
        ("Yui", "Юи Хирасава"),
        ("Azusa", "Адзуса Накано"),
    };

    // ---------- состояние ----------
    private SaveData data = new();
    private readonly List<Skin> skins = new();
    private readonly List<ToggleButton> skinChips = new();
    private readonly ClickSound sound = new();
    private int currentSkin;
    private Bitmap? currentBitmap;
    private int saveTick;

    // ---------- элементы ----------
    private readonly TextBlock scoreText = new();
    private readonly TextBlock infoText = new();
    private readonly TextBlock statusText = new();
    private readonly TextBlock placeholderText = new();
    private readonly TextBlock clickTitle = new();
    private readonly TextBlock clickDesc = new();
    private readonly TextBlock autoTitle = new();
    private readonly TextBlock autoDesc = new();
    private readonly Image image = new();
    private readonly Border clickArea = new();
    private readonly Canvas floatLayer = new() { IsHitTestVisible = false };
    private readonly List<Floater> floaters = new();
    private readonly Random rng = new();
    private readonly DispatcherTimer floatTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Button btnClickUp = new();
    private readonly Button btnAutoUp = new();
    private readonly ToggleButton soundChip = new();
    private readonly WrapPanel chipsPanel = new();
    private readonly DispatcherTimer gameTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer audioTimer = new() { Interval = TimeSpan.FromMilliseconds(15) };

    // ---------- формулы ----------
    private long ClickPower => data.ClickLevel;
    private long AutoPower => data.AutoLevel;
    private long ClickUpCost => (long)(20 * Math.Pow(1.6, data.ClickLevel - 1));
    private long AutoUpCost => (long)(50 * Math.Pow(1.7, data.AutoLevel));

    public MainWindow()
    {
        Title = "K-On! Clicker";
        Width = 480;
        Height = 780;
        MinWidth = 400;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        LoadData();
        LoadSkins();
        sound.Load(soundsDir);

        BuildUi();
        BuildSkinChips();

        int start = skins.FindIndex(s => s.Folder.Equals(data.SkinFolder, StringComparison.OrdinalIgnoreCase));
        SetSkin(start < 0 ? 0 : start);
        RefreshUi();

        gameTimer.Tick += (_, _) =>
        {
            if (AutoPower > 0)
            {
                data.Score += AutoPower;
                RefreshUi();
            }
            if (++saveTick >= 10) { saveTick = 0; SaveGame(); }
        };
        gameTimer.Start();

        floatTimer.Tick += (_, _) => TickFloaters();

        if (sound.IsReady)
        {
            audioTimer.Tick += (_, _) => sound.Update();
            audioTimer.Start();
        }

        Closing += (_, _) =>
        {
            SaveGame();
            sound.Dispose();
        };
    }

    // ================= UI (Material 3) =================
    private void BuildUi()
    {
        var root = new DockPanel();

        // --- top app bar ---
        clickTitle.Text = "Сила клика";
        clickTitle.Classes.Add("title");
        clickDesc.Classes.Add("body");
        autoTitle.Text = "Автоклик";
        autoTitle.Classes.Add("title");
        autoDesc.Classes.Add("body");

        var appTitle = new TextBlock { Text = "K-On! Clicker", VerticalAlignment = VerticalAlignment.Center };
        appTitle.Classes.Add("headline");

        soundChip.Classes.Add("chip");
        soundChip.IsChecked = data.SoundOn;
        soundChip.Click += (_, _) =>
        {
            data.SoundOn = soundChip.IsChecked ?? false;
            RefreshUi();
        };

        var topBar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(24, 16, 16, 0)
        };
        Grid.SetColumn(soundChip, 1);
        topBar.Children.Add(appTitle);
        topBar.Children.Add(soundChip);
        DockPanel.SetDock(topBar, Dock.Top);

        // --- счёт ---
        scoreText.Classes.Add("display");
        infoText.Classes.Add("body");
        infoText.HorizontalAlignment = HorizontalAlignment.Center;

        var scoreBlock = new StackPanel { Margin = new Thickness(0, 12, 0, 8), Spacing = 0 };
        scoreBlock.Children.Add(scoreText);
        scoreBlock.Children.Add(infoText);
        DockPanel.SetDock(scoreBlock, Dock.Top);

        // --- карточки апгрейдов ---
        btnClickUp.Classes.Add("filled");
        btnAutoUp.Classes.Add("tonal");
        btnClickUp.Click += (_, _) => BuyClickUpgrade();
        btnAutoUp.Click += (_, _) => BuyAutoUpgrade();

        // В Avalonia 11.2 у Grid нет ColumnSpacing, поэтому промежуток — отдельная колонка 12px
        var upgrades = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*") };
        var cardClick = UpgradeCard(clickTitle, clickDesc, btnClickUp);
        var cardAuto = UpgradeCard(autoTitle, autoDesc, btnAutoUp);
        Grid.SetColumn(cardAuto, 2);
        upgrades.Children.Add(cardClick);
        upgrades.Children.Add(cardAuto);

        // --- выбор персонажа (filter chips) ---
        chipsPanel.HorizontalAlignment = HorizontalAlignment.Center;
        statusText.Classes.Add("label");
        statusText.HorizontalAlignment = HorizontalAlignment.Center;
        statusText.TextAlignment = TextAlignment.Center;

        var bottom = new StackPanel { Margin = new Thickness(16, 8, 16, 16), Spacing = 8 };
        bottom.Children.Add(upgrades);
        bottom.Children.Add(chipsPanel);
        bottom.Children.Add(statusText);
        DockPanel.SetDock(bottom, Dock.Bottom);

        // --- центральная карточка: кликабельный персонаж ---
        image.Stretch = Stretch.Uniform;
        image.Margin = new Thickness(20);

        placeholderText.TextAlignment = TextAlignment.Center;
        placeholderText.TextWrapping = TextWrapping.Wrap;
        placeholderText.FontSize = 18;
        placeholderText.Classes.Add("body");
        placeholderText.HorizontalAlignment = HorizontalAlignment.Center;
        placeholderText.VerticalAlignment = VerticalAlignment.Center;
        placeholderText.Margin = new Thickness(24);

        var content = new Grid();
        content.Children.Add(image);
        content.Children.Add(placeholderText);
        content.Children.Add(floatLayer);

        clickArea.Classes.Add("card");
        clickArea.Margin = new Thickness(16, 4, 16, 12);
        clickArea.Cursor = new Cursor(StandardCursorType.Hand);
        clickArea.ClipToBounds = true;
        clickArea.Child = content;
        clickArea.RenderTransform = new ScaleTransform(1, 1);

        clickArea.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(clickArea).Properties.IsLeftButtonPressed) return;
            clickArea.RenderTransform = new ScaleTransform(0.97, 0.97); // эффект нажатия
            data.Score += ClickPower;
            if (data.SoundOn) sound.Play();
            SpawnFloater(e.GetPosition(floatLayer));
            RefreshUi();
        };
        clickArea.PointerReleased += (_, _) => clickArea.RenderTransform = new ScaleTransform(1, 1);
        clickArea.PointerCaptureLost += (_, _) => clickArea.RenderTransform = new ScaleTransform(1, 1);

        // Последний добавленный элемент заполняет оставшееся место
        root.Children.Add(topBar);
        root.Children.Add(scoreBlock);
        root.Children.Add(bottom);
        root.Children.Add(clickArea);

        Content = root;
    }

    private static Border UpgradeCard(TextBlock title, TextBlock desc, Button button)
    {
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.Margin = new Thickness(0, 10, 0, 0);

        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(title);
        stack.Children.Add(desc);
        stack.Children.Add(button);

        var card = new Border { Child = stack };
        card.Classes.Add("cardSmall");
        return card;
    }

    private void BuildSkinChips()
    {
        chipsPanel.Children.Clear();
        skinChips.Clear();

        for (int i = 0; i < skins.Count; i++)
        {
            int index = i;
            var chip = new ToggleButton { Content = skins[i].Title };
            chip.Classes.Add("chip");
            chip.Click += (_, _) => SetSkin(index);
            skinChips.Add(chip);
            chipsPanel.Children.Add(chip);
        }
    }

    private void RefreshUi()
    {
        scoreText.Text = data.Score.ToString("N0");
        infoText.Text = $"очков  •  +{ClickPower} за клик  •  +{AutoPower}/сек";

        clickDesc.Text = $"Ур. {data.ClickLevel}  •  +{ClickPower} за клик";
        autoDesc.Text = $"Ур. {data.AutoLevel}  •  +{AutoPower} в секунду";
        btnClickUp.Content = $"Купить  •  {ClickUpCost:N0}";
        btnAutoUp.Content = $"Купить  •  {AutoUpCost:N0}";
        btnClickUp.IsEnabled = data.Score >= ClickUpCost;
        btnAutoUp.IsEnabled = data.Score >= AutoUpCost;

        soundChip.Content = data.SoundOn ? "Звук: вкл" : "Звук: выкл";
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (skins.Count == 0) { statusText.Text = ""; return; }

        string soundInfo = sound.IsReady
            ? $"звук: {sound.FileName}"
            : "звук не найден — положи click.wav в папку Sounds";
        statusText.Text = $"{skins[currentSkin].Title}  •  {soundInfo}";
    }

    // ================= Всплывающие «+N» =================
    private sealed class Floater
    {
        public TextBlock Text = null!;
        public double X, Y, Age;
    }

    private const double FloaterLifetime = 0.8;   // секунд
    private const double FloaterRise = 90;        // пикселей вверх

    private void SpawnFloater(Point p)
    {
        // не даём накопиться слишком многим при очень быстрых кликах
        if (floaters.Count > 40) return;

        var tb = new TextBlock { Text = $"+{ClickPower}", IsHitTestVisible = false };
        tb.Classes.Add("floater");

        var f = new Floater
        {
            Text = tb,
            X = p.X - 14 + (rng.NextDouble() - 0.5) * 40,
            Y = p.Y - 30
        };
        Canvas.SetLeft(tb, f.X);
        Canvas.SetTop(tb, f.Y);
        floatLayer.Children.Add(tb);
        floaters.Add(f);

        if (!floatTimer.IsEnabled) floatTimer.Start();
    }

    private void TickFloaters()
    {
        const double dt = 0.016;

        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            var f = floaters[i];
            f.Age += dt;
            double t = f.Age / FloaterLifetime;

            if (t >= 1)
            {
                floatLayer.Children.Remove(f.Text);
                floaters.RemoveAt(i);
                continue;
            }

            double eased = 1 - (1 - t) * (1 - t);   // быстро стартует, плавно замедляется
            Canvas.SetTop(f.Text, f.Y - FloaterRise * eased);
            f.Text.Opacity = 1 - t * t;
        }

        if (floaters.Count == 0) floatTimer.Stop();
    }

    // ================= Апгрейды =================
    private void BuyClickUpgrade()
    {
        long cost = ClickUpCost;
        if (data.Score < cost) return;
        data.Score -= cost;
        data.ClickLevel++;
        RefreshUi();
    }

    private void BuyAutoUpgrade()
    {
        long cost = AutoUpCost;
        if (data.Score < cost) return;
        data.Score -= cost;
        data.AutoLevel++;
        RefreshUi();
    }

    // ================= Скины =================
    private void LoadSkins()
    {
        skins.Clear();

        // 1) известные персонажи — всегда в списке, даже если папка пустая
        foreach (var (folder, title) in KnownCharacters)
        {
            skins.Add(new Skin
            {
                Folder = folder,
                Title = title,
                ImagePath = FindImage(Path.Combine(skinsDir, folder))
            });
        }

        // 2) любые другие папки, которые ты добавишь сам
        if (!Directory.Exists(skinsDir)) return;

        foreach (var dir in Directory.GetDirectories(skinsDir).OrderBy(d => d))
        {
            string name = Path.GetFileName(dir);
            if (skins.Any(s => s.Folder.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;

            skins.Add(new Skin { Folder = name, Title = name, ImagePath = FindImage(dir) });
        }
    }

    // В папке берётся файл main.* , иначе первый по алфавиту
    private static string? FindImage(string dir)
    {
        if (!Directory.Exists(dir)) return null;

        return Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
            .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => Path.GetFileNameWithoutExtension(f).Equals("main", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(f => f)
            .FirstOrDefault();
    }

    private void SetSkin(int index)
    {
        if (skins.Count == 0) return;
        currentSkin = Math.Clamp(index, 0, skins.Count - 1);
        var skin = skins[currentSkin];
        data.SkinFolder = skin.Folder;

        image.Source = null;
        currentBitmap?.Dispose();
        currentBitmap = null;

        if (skin.ImagePath != null)
        {
            try { currentBitmap = new Bitmap(skin.ImagePath); }
            catch { currentBitmap = null; }
        }

        image.Source = currentBitmap;
        placeholderText.IsVisible = currentBitmap == null;
        placeholderText.Text = $"{skin.Title}\n\nПоложи картинку в\nSkins/{skin.Folder}";

        for (int i = 0; i < skinChips.Count; i++)
            skinChips[i].IsChecked = i == currentSkin;

        UpdateStatus();
    }

    // ================= Сохранение =================
    private void LoadData()
    {
        try
        {
            if (File.Exists(savePath))
                data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(savePath)) ?? new SaveData();
        }
        catch { data = new SaveData(); }
    }

    private void SaveGame()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            File.WriteAllText(savePath, JsonSerializer.Serialize(data));
        }
        catch { /* не критично */ }
    }
}
