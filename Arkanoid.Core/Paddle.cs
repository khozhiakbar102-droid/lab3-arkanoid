using System;

namespace Arkanoid.Core;


/// <summary> Представляет двумерный вектор или точку в игровом пространстве </summary>

public readonly record struct Vector2D(double X, double Y)
{
   
    /// <summary>Складывает два вектора./// </summary>
    
    public static Vector2D operator +(Vector2D a, Vector2D b) => new(a.X + b.X, a.Y + b.Y);

    ///<summary> Умножает вектор на скалярное значение.</summary>
    public static Vector2D operator *(Vector2D v, double scalar) => new(v.X * scalar, v.Y * scalar);
}

/// <summary>Описывает ограничивающий прямоугольник для расчёта коллизий </summary>
/// <param name="Width">Ширина прямоугольника.</param>
/// <param name="Height">Высота прямоугольника.</param>
public readonly record struct BoundingBox(double X, double Y, double Width, double Height)
{
    /// <summary>Правая граница прямоугольника.</summary>
    public double Right => X + Width;

    /// <summary>Нижняя граница прямоугольника.</summary>
    public double Bottom => Y + Height;

    /// <summary>Координата центра по оси X.</summary>
    public double CenterX => X + Width / 2.0;

    /// <summary>Координата центра по оси Y.</summary>
    public double CenterY => Y + Height / 2.0;

    /// <summary>
    /// Проверяет пересечение текущего прямоугольника с другим.
    /// </summary>
    /// <param name="other">Другой ограничивающий прямоугольник.</param>
    public bool Intersects(BoundingBox other)
    {
        return X < other.Right &&
               Right > other.X &&
               Y < other.Bottom &&
               Bottom > other.Y;
    }
}


/// <summary> Базовый интерфейс для любого объекта на игровом поле, имеющего физические границы. </summary>

public interface ICollidable
{
    
    /// <summary> Возвращает ограничивающий прямоугольник объекта. </summary>
    
    BoundingBox Bounds { get; }
}