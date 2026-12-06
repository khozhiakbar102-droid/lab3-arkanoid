using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Arkanoid.Core;

/// <summary>
/// Перечисление типов выпадающих из кирпичей предметов (бонусов и антибонусов).
/// </summary>
public enum PowerUpType
{
    /// <summary>Расширение платформы.</summary>
    ExpandPaddle,
    /// <summary>Сужение платформы.</summary>
    ShrinkPaddle,
    /// <summary>Замедление всех активных мячей.</summary>
    SlowBall,
    /// <summary>Ускорение всех активных мячей.</summary>
    FastBall,
    /// <summary>Разделение мяча (добавление дополнительного мяча).</summary>
    MultiBall,
    /// <summary>Дополнительная жизнь игрока.</summary>
    ExtraLife
}

/// <summary>Представляет выпадающий из разрушенного кирпича предмет.</summary>
public class PowerUpItem : ICollidable
{
    /// <summary>Координата предмета по оси X.</summary>
    public double X { get; set; }

    /// <summary>Координата предмета по оси Y.</summary>
    public double Y { get; set; }

    /// <summary>Ширина предмета.</summary>
    public double Width { get; set; } = 1.0;

    /// <summary>Высота предмета.</summary>
    public double Height { get; set; } = 1.0;

    /// <summary>Вертикальная скорость падения предмета.</summary>
    public double FallSpeed { get; set; } = 6.0;

    /// <summary>Тип бонусного эффекта.</summary>
    public PowerUpType Type { get; set; }

    /// <inheritdoc />
    [JsonIgnore]
    public BoundingBox Bounds => new(X, Y, Width, Height);

    ///<summary> Конструктор по умолчанию для десериализации.</summary>
    public PowerUpItem() { }

    /// <summary>
    /// Инициализирует новый падающий предмет.
    /// </summary>
    public PowerUpItem(double x, double y, PowerUpType type)
    {
        X = x;
        Y = y;
        Type = type;
    }

    /// <summary>
    /// Перемещает предмет вертикально вниз за указанный шаг времени.
    /// </summary>
    /// <param name="deltaTime">Временной шаг симуляции.</param>
    public void Update(double deltaTime)
    {
        Y += FallSpeed * deltaTime;
    }
}

/// <summary>
/// Абстрактный базовый класс для всех типов кирпичей на игровом поле.
/// Поддерживает полиморфную JSON-сериализацию.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$brickType")]
[JsonDerivedType(typeof(StandardBrick), typeDiscriminator: "standard")]
[JsonDerivedType(typeof(HardBrick), typeDiscriminator: "hard")]
[JsonDerivedType(typeof(UnbreakableBrick), typeDiscriminator: "unbreakable")]
public abstract class BrickBase : ICollidable
{
    /// <summary>Координата левого края кирпича по оси X.</summary>
    public double X { get; set; }

    /// <summary>Координата верхнего края кирпича по оси Y.</summary>
    public double Y { get; set; }

    /// <summary>Ширина кирпича.</summary>
    public double Width { get; set; } = 4.0;

    /// <summary>Высота кирпича.</summary>
    public double Height { get; set; } = 1.0;

    /// <summary>Оставшееся количество ударов до разрушения.</summary>
    public int HitPoints { get; set; }

    /// <summary>Количество очков, начисляемых за разрушение кирпича.</summary>
    public int ScoreValue { get; set; }

    /// <summary>Тип предмета, который выпадет при разрушении (если задан).</summary>
    public PowerUpType? ContainedPowerUp { get; set; }

    /// <summary>Показывает, можно ли разрушить данный кирпич.</summary>
    [JsonIgnore]
    public abstract bool IsBreakable { get; }

    /// <summary>Показывает, разрушен ли кирпич.</summary>
    [JsonIgnore]
    public bool IsDestroyed => IsBreakable && HitPoints <= 0;

    /// <inheritdoc />
    [JsonIgnore]
    public BoundingBox Bounds => new(X, Y, Width, Height);

    /// <summary>
    /// Конструктор по умолчанию для сериализации.
    /// </summary>
    protected BrickBase() { }

    /// <summary>
    /// Инициализирует кирпич заданными координатами и параметрами.
    /// </summary>
    protected BrickBase(double x, double y, int hitPoints, int scoreValue, PowerUpType? powerUp = null)
    {
        X = x;
        Y = y;
        HitPoints = hitPoints;
        ScoreValue = scoreValue;
        ContainedPowerUp = powerUp;
    }

    /// <summary>
    /// Регистрирует попадание мяча по кирпичу.
    /// </summary>
    /// <returns><c>true</c>, если этот удар привёл к полному разрушению кирпича; иначе <c>false</c>.</returns>
    public virtual bool RegisterHit()
    {
        if (!IsBreakable || IsDestroyed)
        {
            return false;
        }

        HitPoints--;
        return HitPoints <= 0;
    }
}

/// <summary>
/// Стандартный кирпич, разрушающийся с одного удара.
/// </summary>
public class StandardBrick : BrickBase
{
    /// <inheritdoc />
    [JsonIgnore]
    public override bool IsBreakable => true;

    /// <summary>Конструктор для сериализации.</summary>
    public StandardBrick() { }

    /// <summary>Создаёт стандартный кирпич на 1 удар.</summary>
    public StandardBrick(double x, double y, PowerUpType? powerUp = null)
        : base(x, y, hitPoints: 1, scoreValue: 50, powerUp) { }
}

/// <summary>
/// Укреплённый кирпич, требующий нескольких попаданий для разрушения.
/// </summary>
public class HardBrick : BrickBase
{
    /// <inheritdoc />
    [JsonIgnore]
    public override bool IsBreakable => true;

    /// <summary>Конструктор для сериализации.</summary>
    public HardBrick() { }

    /// <summary>Создаёт прочный кирпич.</summary>
    public HardBrick(double x, double y, int hitPoints = 3, PowerUpType? powerUp = null)
        : base(x, y, hitPoints, scoreValue: 150, powerUp)
    {
        if (hitPoints < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(hitPoints), "Прочный кирпич должен иметь минимум 2 единицы прочности.");
        }
    }
}

/// <summary>
/// Неразрушимый золотой кирпич.
/// </summary>
public class UnbreakableBrick : BrickBase
{
    /// <inheritdoc />
    [JsonIgnore]
    public override bool IsBreakable => false;

    /// <summary>Конструктор для сериализации.</summary>
    public UnbreakableBrick() { }

    /// <summary>Создаёт неразрушимый кирпич.</summary>
    public UnbreakableBrick(double x, double y)
        : base(x, y, hitPoints: int.MaxValue, scoreValue: 0, powerUp: null) { }

    /// <inheritdoc />
    public override bool RegisterHit() => false;
}







