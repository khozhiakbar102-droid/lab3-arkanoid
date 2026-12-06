using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Arkanoid.Core;

/// <summary>
/// Определяет текущее состояние игровой сессии.
/// </summary>
public enum GameStatus
{
    /// <summary>Игра продолжается.</summary>
    InProgress,
    /// <summary>Все разрушаемые кирпичи уничтожены (Победа).</summary>
    Victory,
    /// <summary>Жизни закончились (Поражение).</summary>
    GameOver
}

/// <summary>
/// Главный класс игрового движка, управляющий состоянием поля, коллизиями и бонусами.
/// Полностью поддерживает сериализацию и десериализацию.
/// </summary>
public class GameSession
{
    /// <summary>Ширина игрового поля.</summary>
    public double FieldWidth { get; set; } = 60.0;

    /// <summary>Высота игрового поля.</summary>
    public double FieldHeight { get; set; } = 24.0;

    /// <summary>Текущее количество очков игрока.</summary>
    public int Score { get; set; }

    /// <summary>Оставшееся количество жизней.</summary>
    public int Lives { get; set; } = 3;

    /// <summary>Текущий статус игры.</summary>
    public GameStatus Status { get; set; } = GameStatus.InProgress;

    /// <summary>Управляемая игроком платформа.</summary>
    public Paddle Paddle { get; set; } = new();

    /// <summary>Список активных мячей на поле.</summary>
    public List<Ball> Balls { get; set; } = new();

    /// <summary>Список кирпичей на уровне.</summary>
    public List<BrickBase> Bricks { get; set; } = new();

    /// <summary>Список падающих в данный момент предметов (бонусов).</summary>
    public List<PowerUpItem> ActivePowerUps { get; set; } = new();

    /// <summary>
    /// Конструктор по умолчанию для JSON-сериализации.
    /// </summary>
    public GameSession() { }

    /// <summary>
    /// Инициализирует новую игровую сессию с заданными размерами поля.
    /// </summary>
    public GameSession(double fieldWidth, double fieldHeight)
    {
        FieldWidth = fieldWidth;
        FieldHeight = fieldHeight;
        Paddle = new Paddle((fieldWidth - 10.0) / 2.0, fieldHeight - 2.0, width: 10.0);
        SpawnDefaultBall();
    }

    /// <summary>
    /// Создаёт стандартный уровень с разными типами кирпичей и спрятанными предметами.
    /// </summary>
    public static GameSession CreateDefaultLevel()
    {
        var session = new GameSession(60.0, 24.0);
        PowerUpType[] powerUpCycle = Enum.GetValues<PowerUpType>();
        int pIndex = 0;

        // Верхний ряд — прочные кирпичи
        for (double x = 4; x <= 50; x += 5)
        {
            PowerUpType? drop = (x % 10 == 0) ? powerUpCycle[pIndex++ % powerUpCycle.Length] : null;
            session.Bricks.Add(new HardBrick(x, 2, hitPoints: 2, drop));
        }

        // Второй и третий ряды — обычные кирпичи с бонусами
        for (double y = 4; y <= 6; y += 2)
        {
            for (double x = 4; x <= 50; x += 5)
            {
                PowerUpType? drop = powerUpCycle[pIndex++ % powerUpCycle.Length];
                session.Bricks.Add(new StandardBrick(x, y, drop));
            }
        }

        // Пара неразрушимых блоков по краям
        session.Bricks.Add(new UnbreakableBrick(14, 8));
        session.Bricks.Add(new UnbreakableBrick(40, 8));

        return session;
    }

    /// <summary>
    /// Создаёт новый мяч над платформой.
    /// </summary>
    public void SpawnDefaultBall()
    {
        double ballX = Paddle.Bounds.CenterX - 0.5;
        double ballY = Paddle.Y - 1.2;
        Balls.Add(new Ball(new Vector2D(ballX, ballY), new Vector2D(8.0, -12.0)));
    }

    /// <summary>
    /// Выполняет один шаг игровой симуляции (перемещение объектов, проверка коллизий, сбор предметов).
    /// </summary>
    /// <param name="deltaTime">Прошедшее время в секундах.</param>
    public void Update(double deltaTime)
    {
        if (Status != GameStatus.InProgress)
        {
            return;
        }

        UpdateBalls(deltaTime);
        UpdatePowerUps(deltaTime);
        CheckVictoryCondition();
    }

    private void UpdateBalls(double deltaTime)
    {
        for (int i = Balls.Count - 1; i >= 0; i--)
        {
            Ball ball = Balls[i];
            ball.Move(deltaTime);

            // Отскок от левой и правой стены
            if (ball.Position.X <= 0)
            {
                ball.Position = new Vector2D(0, ball.Position.Y);
                if (ball.Velocity.X < 0) ball.BounceHorizontal();
            }
            else if (ball.Bounds.Right >= FieldWidth)
            {
                ball.Position = new Vector2D(FieldWidth - ball.Size, ball.Position.Y);
                if (ball.Velocity.X > 0) ball.BounceHorizontal();
            }

            // Отскок от потолка
            if (ball.Position.Y <= 0)
            {
                ball.Position = new Vector2D(ball.Position.X, 0);
                if (ball.Velocity.Y < 0) ball.BounceVertical();
            }

            // Падение за нижнюю границу поля
            if (ball.Position.Y > FieldHeight)
            {
                Balls.RemoveAt(i);
                continue;
            }

            // Столкновение с платформой
            if (ball.Velocity.Y > 0 && ball.Bounds.Intersects(Paddle.Bounds))
            {
                ball.Position = new Vector2D(ball.Position.X, Paddle.Y - ball.Size);
                ball.BounceOffPaddle(Paddle);
            }

            // Столкновение с кирпичами
            for (int b = Bricks.Count - 1; b >= 0; b--)
            {
                BrickBase brick = Bricks[b];
                if (!ball.Bounds.Intersects(brick.Bounds))
                {
                    continue;
                }

                ResolveBallBrickBounce(ball, brick);

                bool destroyed = brick.RegisterHit();
                if (destroyed)
                {
                    Score += brick.ScoreValue;
                    if (brick.ContainedPowerUp.HasValue)
                    {
                        ActivePowerUps.Add(new PowerUpItem(
                            brick.Bounds.CenterX,
                            brick.Bounds.CenterY,
                            brick.ContainedPowerUp.Value));
                    }
                    Bricks.RemoveAt(b);
                }

                break; // Один кирпич за такт для одного мяча
            }
        }

        // Если все мячи потеряны
        if (Balls.Count == 0)
        {
            Lives--;
            if (Lives <= 0)
            {
                Status = GameStatus.GameOver;
            }
            else
            {
                SpawnDefaultBall();
            }
        }
    }

    private static void ResolveBallBrickBounce(Ball ball, BrickBase brick)
    {
        BoundingBox b = ball.Bounds;
        BoundingBox br = brick.Bounds;

        double overlapLeft = b.Right - br.X;
        double overlapRight = br.Right - b.X;
        double overlapTop = b.Bottom - br.Y;
        double overlapBottom = br.Bottom - b.Y;

        double minOverlapX = Math.Min(overlapLeft, overlapRight);
        double minOverlapY = Math.Min(overlapTop, overlapBottom);

        if (minOverlapX < minOverlapY)
        {
            double newX = overlapLeft < overlapRight ? br.X - ball.Size : br.Right;
            ball.Position = new Vector2D(newX, ball.Position.Y);
            ball.BounceHorizontal();
        }
        else
        {
            double newY = overlapTop < overlapBottom ? br.Y - ball.Size : br.Bottom;
            ball.Position = new Vector2D(ball.Position.X, newY);
            ball.BounceVertical();
        }
    }

    private void UpdatePowerUps(double deltaTime)
    {
        for (int i = ActivePowerUps.Count - 1; i >= 0; i--)
        {
            PowerUpItem item = ActivePowerUps[i];
            item.Update(deltaTime);

            if (item.Bounds.Intersects(Paddle.Bounds))
            {
                ApplyPowerUp(item.Type);
                Score += 25;
                ActivePowerUps.RemoveAt(i);
            }
            else if (item.Y > FieldHeight)
            {
                ActivePowerUps.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Применяет эффект подобранного предмета к текущей игровой сессии.
    /// </summary>
    /// <param name="type">Тип подобранного бонуса.</param>
    public void ApplyPowerUp(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.ExpandPaddle:
                Paddle.Resize(+4.0, FieldWidth);
                break;
            case PowerUpType.ShrinkPaddle:
                Paddle.Resize(-3.0, FieldWidth);
                break;
            case PowerUpType.SlowBall:
                foreach (var ball in Balls) ball.ScaleSpeed(0.75);
                break;
            case PowerUpType.FastBall:
                foreach (var ball in Balls) ball.ScaleSpeed(1.25);
                break;
            case PowerUpType.MultiBall:
                if (Balls.Count > 0)
                {
                    Ball source = Balls[0];
                    Balls.Add(new Ball(source.Position, new Vector2D(-source.Velocity.X, -Math.Abs(source.Velocity.Y))));
                }
                break;
            case PowerUpType.ExtraLife:
                Lives++;
                break;
        }
    }

    private void CheckVictoryCondition()
    {
        bool anyBreakableRemaining = Bricks.Any(b => b.IsBreakable);
        if (!anyBreakableRemaining)
        {
            Status = GameStatus.Victory;
        }
    }
}

/// <summary>
/// Интерфейс сервиса сохранения и загрузки состояния игры.
/// </summary>
public interface IGameStateService
{
    /// <summary>Сериализует состояние игры в строку JSON.</summary>
    string Serialize(GameSession session);

    /// <summary>Десериализует состояние игры из строки JSON.</summary>
    GameSession Deserialize(string json);

    /// <summary>Сохраняет состояние игры в файл.</summary>
    void SaveToFile(GameSession session, string filePath);

    /// <summary>Загружает состояние игры из файла.</summary>
    GameSession LoadFromFile(string filePath);
}

/// <summary>
/// Сервис сохранения и восстановления состояния игры в формате JSON.
/// </summary>
public class JsonGameStateService : IGameStateService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <inheritdoc />
    public string Serialize(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return JsonSerializer.Serialize(session, Options);
    }

    /// <inheritdoc />
    public GameSession Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<GameSession>(json, Options)
               ?? throw new InvalidOperationException("Не удалось десериализовать состояние игры.");
    }

    /// <inheritdoc />
    public void SaveToFile(GameSession session, string filePath)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string json = Serialize(session);
        File.WriteAllText(filePath, json);
    }

    /// <inheritdoc />
    public GameSession LoadFromFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Файл сохранения не найден.", filePath);
        }

        string json = File.ReadAllText(filePath);
        return Deserialize(json);
    }
}