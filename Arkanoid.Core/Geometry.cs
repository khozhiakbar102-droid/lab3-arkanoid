using System;
using System.Text.Json.Serialization;

namespace Arkanoid.Core;


/// <summary> Представляет управляемую игроком платформу (ракетку)./// </summary>

public class Paddle : ICollidable
{
    /// <summary>Минимально допустимая ширина платформы.</summary>
    public const double MinWidth = 4.0;

    /// <summary>Максимально допустимая ширина платформы.</summary>
    public const double MaxWidth = 20.0;

    /// <summary>Координата левого края платформы по оси X.</summary>
    public double X { get; set; }

    /// <summary>Координата верхнего края платформы по оси Y.</summary>
    public double Y { get; set; }

    /// <summary>Текущая ширина платформы.</summary>
    public double Width { get; set; }

    /// <summary>Высота платформы.</summary>
    public double Height { get; set; } = 1.0;

    /// <summary>Скорость перемещения платформы за один шаг.</summary>
    public double Speed { get; set; } = 2.5;

    /// <inheritdoc />
    [JsonIgnore]
    public BoundingBox Bounds => new(X, Y, Width, Height);

    // Конструктор по умолчанию для десериализации.
    public Paddle() { }

    
    // Инициализирует новый экземпляр платформы.
    public Paddle(double x, double y, double width = 10.0)
    {
        X = x;
        Y = y;
        Width = Math.Clamp(width, MinWidth, MaxWidth);
    }

    /// <summary>
    /// Перемещает платформу влево в пределах игрового поля.
    /// </summary>
    /// <param name="minX">Левая граница поля.</param>
    public void MoveLeft(double minX = 0)
    {
        X = Math.Max(minX, X - Speed);
    }

    /// <summary>
    /// Перемещает платформу вправо в пределах игрового поля.
    /// </summary>
    /// <param name="maxX">Правая граница поля.</param>
    public void MoveRight(double maxX)
    {
        X = Math.Min(maxX - Width, X + Speed);
    }

    /// <summary>
    /// Изменяет ширину платформы с учётом ограничений и границ поля.
    /// </summary>
    /// <param name="delta">Величина изменения ширины.</param>
    /// <param name="fieldWidth">Общая ширина игрового поля.</param>
    public void Resize(double delta, double fieldWidth)
    {
        Width = Math.Clamp(Width + delta, MinWidth, MaxWidth);
        if (X + Width > fieldWidth)
        {
            X = Math.Max(0, fieldWidth - Width);
        }
    }

    /// <summary>
    /// Плавное перемещение платформы с учётом шага времени (для ГПИ).
    /// </summary>
    /// <param name="direction">-1 влево, +1 вправо.</param>
    public void MoveSmooth(double direction, double deltaTime, double fieldWidth)
    {
        double smoothSpeed = Speed * 16.0;
        X = Math.Clamp(X + direction * smoothSpeed * deltaTime, 0, fieldWidth - Width);
    }

    /// <summary>
    /// Центрирует платформу по заданной логической координате X (для управления мышью).
    /// </summary>
    public void MoveToCenter(double centerX, double fieldWidth)
    {
        X = Math.Clamp(centerX - Width / 2.0, 0, fieldWidth - Width);
    }
}

/// <summary>
/// Представляет игровой мяч, перемещающийся по полю и разрушающий кирпичи.
/// </summary>
public class Ball : ICollidable
{
    /// <summary>Текущая позиция верхнего левого угла мяча.</summary>
    public Vector2D Position { get; set; }

    /// <summary>Текущий вектор скорости мяча.</summary>
    public Vector2D Velocity { get; set; }

    /// <summary>Размер стороны квадрата мяча.</summary>
    public double Size { get; set; } = 1.0;

    /// <inheritdoc />
    [JsonIgnore]
    public BoundingBox Bounds => new(Position.X, Position.Y, Size, Size);

    /// <summary>
    /// Конструктор по умолчанию для десериализации.
    /// </summary>
    public Ball() { }

    /// <summary>
    /// Инициализирует новый экземпляр мяча.
    /// </summary>
    public Ball(Vector2D position, Vector2D velocity, double size = 1.0)
    {
        Position = position;
        Velocity = velocity;
        Size = size;
    }

    /// <summary>
    /// Обновляет координаты мяча за указанный интервал времени.
    /// </summary>
    /// <param name="deltaTime">Временной шаг симуляции.</param>
    public void Move(double deltaTime)
    {
        Position += Velocity * deltaTime;
    }
    /// <summary>
    /// Инвертирует вертикальную составляющую скорости.
    /// </summary>
    public void BounceVertical() => Velocity = new Vector2D(Velocity.X, -Velocity.Y);

    /// <summary>
    /// Рассчитывает угол отскока от платформы в зависимости от точки касания.
    /// </summary>
    /// <param name="paddle">Платформа игрока.</param>
    public void BounceOffPaddle(Paddle paddle)
    {
        ArgumentNullException.ThrowIfNull(paddle);

        double speed = Math.Sqrt(Velocity.X * Velocity.X + Velocity.Y * Velocity.Y);
        if (speed < 0.001) speed = 15.0;

        // Относительное смещение от центра платформы в диапазоне [-1; 1]
        double relativeIntersect = (Bounds.CenterX - paddle.Bounds.CenterX) / (paddle.Width / 2.0);
        relativeIntersect = Math.Clamp(relativeIntersect, -0.9, 0.9);

        // Максимальный угол отклонения от вертикали — 60 градусов (PI / 3)
        double bounceAngle = relativeIntersect * (Math.PI / 3.0);

        double newVx = speed * Math.Sin(bounceAngle);
        double newVy = -Math.Abs(speed * Math.Cos(bounceAngle)); // Всегда вверх

        Velocity = new Vector2D(newVx, newVy);
    }

    /// <summary>
    /// Изменяет модуль скорости мяча на заданный множитель.
    /// </summary>
    /// <param name="multiplier">Множитель скорости.</param>
    public void ScaleSpeed(double multiplier)
    {
        Velocity *= multiplier;
    }

    public void BounceHorizontal()
    {
        Velocity = new Vector2D(-Velocity.X, Velocity.Y);
        EnsureMinimumVerticalVelocity();
    }

    /// <summary>
    /// Гарантирует, что вертикальная составляющая скорости не станет слишком малой.
    /// </summary>
    public void EnsureMinimumVerticalVelocity(double minRatio = 0.25)
    {
        double speed = Math.Sqrt(Velocity.X * Velocity.X + Velocity.Y * Velocity.Y);
        if (speed <= 0.001) return;

        double minVy = speed * minRatio;
        if (Math.Abs(Velocity.Y) < minVy)
        {
            double signY = Velocity.Y >= 0 ? 1.0 : -1.0;
            double signX = Velocity.X >= 0 ? 1.0 : -1.0;
            double newVy = signY * minVy;
            double newVx = signX * Math.Sqrt(Math.Max(0, speed * speed - newVy * newVy));
            Velocity = new Vector2D(newVx, newVy);
        }
    }
}