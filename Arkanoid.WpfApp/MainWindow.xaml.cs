using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Arkanoid.Core;

namespace Arkanoid.WpfApp;

public partial class MainWindow : Window
{
    private const string SaveFilePath = "savegame.json";

    private readonly IGameStateService _stateService = new JsonGameStateService();
    private readonly DispatcherTimer _gameTimer;
    private readonly Stopwatch _stopwatch = new();

    private GameSession _session;
    private bool _isPaused = true;
    private bool _isWaitingStart = true;
    private bool _hasSavedFileOnStart;
    private bool _leftPressed;
    private bool _rightPressed;

    // Замороженные кисти — создаются один раз для высокой производительности
    private static readonly Brush StandardBrickBrush = CreateBrush("#3B82F6");
    private static readonly Brush HardBrickBrush = CreateBrush("#F59E0B");
    private static readonly Brush DamagedHardBrickBrush = CreateBrush("#FBBF24");
    private static readonly Brush UnbreakableBrickBrush = CreateBrush("#64748B");
    private static readonly Brush PaddleBrush = CreateBrush("#38BDF8");
    private static readonly Brush BallBrush = CreateBrush("#F8FAFC");

    private static readonly Brush ExpandBrush = CreateBrush("#22C55E");
    private static readonly Brush ShrinkBrush = CreateBrush("#EF4444");
    private static readonly Brush SlowBrush = CreateBrush("#38BDF8");
    private static readonly Brush FastBrush = CreateBrush("#F97316");
    private static readonly Brush MultiBrush = CreateBrush("#A855F7");
    private static readonly Brush LifeBrush = CreateBrush("#EC4899");

    public MainWindow()
    {
        InitializeComponent();

        _gameTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16) // ~60 FPS
        };
        _gameTimer.Tick += GameLoop_Tick;

        _session = GameSession.CreateDefaultLevel();
        _hasSavedFileOnStart = File.Exists(SaveFilePath);

        if (_hasSavedFileOnStart)
        {
            ShowOverlay("ARKANOID", "Найдено сохранение (savegame.json)", "Загрузить сохранение", showSecondary: true);
        }
        else
        {
            ShowOverlay("ARKANOID", "Нажмите кнопку, чтобы начать партию", "Начать игру", showSecondary: false);
        }

        Render();
    }

    private void GameLoop_Tick(object? sender, EventArgs e)
    {
        if (_isPaused || _session.Status != GameStatus.InProgress)
            return;

        double deltaTime = Math.Min(_stopwatch.Elapsed.TotalSeconds, 0.05);
        _stopwatch.Restart();

        // Плавное управление с клавиатуры
        if (_leftPressed)
            _session.Paddle.MoveSmooth(-1, deltaTime, _session.FieldWidth);
        if (_rightPressed)
            _session.Paddle.MoveSmooth(1, deltaTime, _session.FieldWidth);

        _session.Update(deltaTime);
        Render();

        if (_session.Status != GameStatus.InProgress)
        {
            HandleGameEnded();
        }
    }

    private void Render()
    {
        double scaleX = GameCanvas.Width / _session.FieldWidth;
        double scaleY = GameCanvas.Height / _session.FieldHeight;

        GameCanvas.Children.Clear();

        // 1. Кирпичи
        foreach (var brick in _session.Bricks)
        {
            Brush fill = brick switch
            {
                UnbreakableBrick => UnbreakableBrickBrush,
                HardBrick h when h.HitPoints >= 2 => HardBrickBrush,
                HardBrick => DamagedHardBrickBrush,
                _ => StandardBrickBrush
            };

            var rect = new Rectangle
            {
                Width = Math.Max(4, brick.Width * scaleX - 3),
                Height = Math.Max(4, brick.Height * scaleY - 3),
                RadiusX = 4,
                RadiusY = 4,
                Fill = fill,
                Stroke = Brushes.White,
                StrokeThickness = brick is HardBrick { HitPoints: >= 2 } ? 1.2 : 0.4
            };

            Canvas.SetLeft(rect, brick.X * scaleX + 1.5);
            Canvas.SetTop(rect, brick.Y * scaleY + 1.5);
            GameCanvas.Children.Add(rect);
        }

        // 2. Падающие бонусы (цветные капсулы со значками)
        foreach (var item in _session.ActivePowerUps)
        {
            (Brush bg, string icon) = GetPowerUpVisual(item.Type);

            const double pillW = 34;
            const double pillH = 20;

            var capsule = new Border
            {
                Width = pillW,
                Height = pillH,
                CornerRadius = new CornerRadius(9),
                Background = bg,
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1.2),
                Child = new TextBlock
                {
                    Text = icon,
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            Canvas.SetLeft(capsule, item.Bounds.CenterX * scaleX - pillW / 2);
            Canvas.SetTop(capsule, item.Bounds.CenterY * scaleY - pillH / 2);
            GameCanvas.Children.Add(capsule);
        }

        // 3. Платформа
        var paddleRect = new Rectangle
        {
            Width = _session.Paddle.Width * scaleX,
            Height = Math.Max(12, _session.Paddle.Height * scaleY - 4),
            RadiusX = 7,
            RadiusY = 7,
            Fill = PaddleBrush,
            Stroke = Brushes.White,
            StrokeThickness = 1
        };
        Canvas.SetLeft(paddleRect, _session.Paddle.X * scaleX);
        Canvas.SetTop(paddleRect, _session.Paddle.Y * scaleY + 2);
        GameCanvas.Children.Add(paddleRect);

        // 4. Мячи (идеальный круг, центрированный по хитбоксу)
        double ballDiameter = Math.Min(scaleX, scaleY);
        foreach (var ball in _session.Balls)
        {
            var ellipse = new Ellipse
            {
                Width = ballDiameter,
                Height = ballDiameter,
                Fill = BallBrush,
                Stroke = PaddleBrush,
                StrokeThickness = 1.5
            };

            Canvas.SetLeft(ellipse, ball.Bounds.CenterX * scaleX - ballDiameter / 2);
            Canvas.SetTop(ellipse, ball.Bounds.CenterY * scaleY - ballDiameter / 2);
            GameCanvas.Children.Add(ellipse);
        }

        // 5. Обновление HUD
        ScoreText.Text = $"СЧЁТ: {_session.Score}";
        LivesText.Text = _session.Lives > 0 ? new string('♥', _session.Lives) : "✖";
    }

    private static (Brush Color, string Icon) GetPowerUpVisual(PowerUpType type) => type switch
    {
        PowerUpType.ExpandPaddle => (ExpandBrush, "◄►"),
        PowerUpType.ShrinkPaddle => (ShrinkBrush, "►◄"),
        PowerUpType.SlowBall => (SlowBrush, "▼"),
        PowerUpType.FastBall => (FastBrush, "⚡"),
        PowerUpType.MultiBall => (MultiBrush, "×2"),
        PowerUpType.ExtraLife => (LifeBrush, "♥"),
        _ => (Brushes.Gray, "?")
    };

    private static SolidColorBrush CreateBrush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    // --- Управление мышью и клавиатурой ---

    private void GameCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (MouseControlCheckBox.IsChecked != true || _isPaused || _session.Status != GameStatus.InProgress)
            return;

        double mouseX = e.GetPosition(GameCanvas).X;
        double logicalX = mouseX / (GameCanvas.Width / _session.FieldWidth);
        _session.Paddle.MoveToCenter(logicalX, _session.FieldWidth);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left:
            case Key.A:
                _leftPressed = true;
                break;
            case Key.Right:
            case Key.D:
                _rightPressed = true;
                break;
            case Key.Space:
            case Key.P:
                if (!_isWaitingStart && _session.Status == GameStatus.InProgress)
                    TogglePause();
                e.Handled = true;
                break;
            case Key.S:
                if (_session.Status == GameStatus.InProgress && !_isWaitingStart)
                    SaveGame();
                break;
        }
    }

    private void Window_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.A) _leftPressed = false;
        if (e.Key is Key.Right or Key.D) _rightPressed = false;
    }

    // --- Управление состоянием игры и кнопками ---

    private void StartNewGame()
    {
        _session = GameSession.CreateDefaultLevel();
        _isWaitingStart = false;
        _hasSavedFileOnStart = false;
        _leftPressed = false;
        _rightPressed = false;
        StatusHintText.Text = string.Empty;
        ResumeGame();
        Render();
    }

    private void LoadSavedGame()
    {
        try
        {
            _session = _stateService.LoadFromFile(SaveFilePath);
            StatusHintText.Text = "Сохранение загружено";
        }
        catch
        {
            _session = GameSession.CreateDefaultLevel();
            StatusHintText.Text = "Ошибка загрузки — начата новая игра";
        }

        _isWaitingStart = false;
        _hasSavedFileOnStart = false;
        ResumeGame();
        Render();
    }

    private void SaveGame()
    {
        if (_session.Status != GameStatus.InProgress)
            return;

        _stateService.SaveToFile(_session, SaveFilePath);
        StatusHintText.Text = "Сохранено в savegame.json";
    }

    private void TogglePause()
    {
        if (_isPaused)
        {
            ResumeGame();
        }
        else
        {
            _isPaused = true;
            _gameTimer.Stop();
            _stopwatch.Reset();
            ShowOverlay("ПАУЗА", "Нажмите Space или «Продолжить»", "Продолжить", showSecondary: true);
        }
    }

    private void ResumeGame()
    {
        _isPaused = false;
        OverlayPanel.Visibility = Visibility.Collapsed;
        _stopwatch.Restart();
        _gameTimer.Start();
    }

    private void HandleGameEnded()
    {
        _isPaused = true;
        _gameTimer.Stop();
        _stopwatch.Reset();

        if (File.Exists(SaveFilePath))
            File.Delete(SaveFilePath);

        string title = _session.Status == GameStatus.Victory ? "ПОБЕДА!" : "ИГРА ОКОНЧЕНА";
        ShowOverlay(title, $"Итоговый счёт: {_session.Score}", "Сыграть ещё раз", showSecondary: false);
    }

    private void ShowOverlay(string title, string subtitle, string primaryText, bool showSecondary)
    {
        OverlayTitleText.Text = title;
        OverlaySubtitleText.Text = subtitle;
        PrimaryOverlayButton.Content = primaryText;
        SecondaryOverlayButton.Visibility = showSecondary ? Visibility.Visible : Visibility.Collapsed;
        OverlayPanel.Visibility = Visibility.Visible;
    }

    private void PrimaryOverlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_hasSavedFileOnStart)
            LoadSavedGame();
        else if (_isWaitingStart || _session.Status != GameStatus.InProgress)
            StartNewGame();
        else
            ResumeGame();
    }

    private void NewGameButton_Click(object sender, RoutedEventArgs e) => StartNewGame();

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_isWaitingStart && _session.Status == GameStatus.InProgress)
            TogglePause();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e) => SaveGame();
}