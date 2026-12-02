using System;
using System.IO;
using System.Text;
using System.Threading;
using Arkanoid.Core;

namespace Arkanoid.ConsoleApp;

internal static class Program
{
    private const string SaveFilePath = "savegame.json";

    private static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        var stateService = new JsonGameStateService();

        bool playAgain = true;

        // Внешний цикл для перезапуска игры
        while (playAgain)
        {
            GameSession session;

            if (File.Exists(SaveFilePath))
            {
                Console.WriteLine("Найдено сохранение (savegame.json). Загрузить игру? (Y/N): ");
                ConsoleKey key = Console.ReadKey(intercept: true).Key;
                if (key == ConsoleKey.Y)
                {
                    try
                    {
                        session = stateService.LoadFromFile(SaveFilePath);
                        Console.WriteLine("Состояние успешно восстановлено!");
                        Thread.Sleep(600);
                    }
                    catch
                    {
                        Console.WriteLine("Ошибка загрузки сохранения. Начинаем новую игру.");
                        Thread.Sleep(1000);
                        session = GameSession.CreateDefaultLevel();
                    }
                }
                else
                {
                    session = GameSession.CreateDefaultLevel();
                }
            }
            else
            {
                session = GameSession.CreateDefaultLevel();
            }

            Console.CursorVisible = false;
            Console.Clear();

            bool isRunning = true;
            const double deltaTime = 0.05;

            // Внутренний игровой цикл (один матч)
            while (isRunning && session.Status == GameStatus.InProgress)
            {
                while (Console.KeyAvailable)
                {
                    ConsoleKey key = Console.ReadKey(intercept: true).Key;
                    switch (key)
                    {
                        case ConsoleKey.LeftArrow:
                        case ConsoleKey.A:
                            session.Paddle.MoveLeft(0);
                            break;
                        case ConsoleKey.RightArrow:
                        case ConsoleKey.D:
                            session.Paddle.MoveRight(session.FieldWidth);
                            break;
                        case ConsoleKey.S:
                            stateService.SaveToFile(session, SaveFilePath);
                            DrawFooterMessage("Игра сохранена в savegame.json и закрыта.");
                            Thread.Sleep(1000);
                            return; // Выход из приложения
                        case ConsoleKey.Escape:
                            isRunning = false;
                            break;
                    }
                }

                session.Update(deltaTime);
                RenderToConsole(session);
                Thread.Sleep(45);
            }

            // Обработка окончания игры (Победа или Поражение)
            Console.SetCursorPosition(0, (int)session.FieldHeight + 4);
            Console.CursorVisible = true;

            if (session.Status == GameStatus.Victory)
            {
                Console.WriteLine($"\nПОБЕДА! Итоговый счёт: {session.Score}");
            }
            else if (session.Status == GameStatus.GameOver)
            {
                Console.WriteLine($"\nИГРА ОКОНЧЕНА! Итоговый счёт: {session.Score}");
            }

            // Удаляем файл сохранения, так как партия завершена
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
            }

            // Запрос на повторный запуск
            Console.WriteLine("\nХотите сыграть ещё раз? (Y - Да / N - Выход): ");
            ConsoleKey restartKey = Console.ReadKey(intercept: true).Key;

            if (restartKey != ConsoleKey.Y)
            {
                playAgain = false; // Выход из внешнего цикла, завершение программы
            }
            else
            {
                Console.Clear(); // Очистка экрана перед новой игрой
            }
        }
    }

    private static void RenderToConsole(GameSession session)
    {
        int width = (int)session.FieldWidth;
        int height = (int)session.FieldHeight;
        char[,] buffer = new char[height, width];

        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                buffer[y, x] = ' ';

        // Отрисовка кирпичей
        foreach (var brick in session.Bricks)
        {
            char symbol = brick switch
            {
                UnbreakableBrick => '█',
                HardBrick h when h.HitPoints >= 2 => '#',
                _ => '='
            };

            int by = Math.Clamp((int)Math.Round(brick.Y), 0, height - 1);
            int startX = Math.Clamp((int)Math.Round(brick.X), 0, width - 1);
            int endX = Math.Clamp((int)Math.Round(brick.Bounds.Right), 0, width);

            for (int x = startX; x < endX; x++)
            {
                buffer[by, x] = symbol;
            }
        }

        // Отрисовка падающих предметов
        foreach (var item in session.ActivePowerUps)
        {
            int ix = Math.Clamp((int)Math.Round(item.X), 0, width - 1);
            int iy = Math.Clamp((int)Math.Round(item.Y), 0, height - 1);
            buffer[iy, ix] = item.Type switch
            {
                PowerUpType.ExpandPaddle => 'E',
                PowerUpType.ShrinkPaddle => 'D',
                PowerUpType.SlowBall => 'S',
                PowerUpType.FastBall => 'F',
                PowerUpType.MultiBall => 'M',
                PowerUpType.ExtraLife => '+',
                _ => '?'
            };
        }

        // Отрисовка платформы
        int py = Math.Clamp((int)Math.Round(session.Paddle.Y), 0, height - 1);
        int pStart = Math.Clamp((int)Math.Round(session.Paddle.X), 0, width - 1);
        int pEnd = Math.Clamp((int)Math.Round(session.Paddle.Bounds.Right), 0, width);
        for (int x = pStart; x < pEnd; x++)
        {
            buffer[py, x] = '▀';
        }

        // Отрисовка мячей
        foreach (var ball in session.Balls)
        {
            int bx = Math.Clamp((int)Math.Round(ball.Position.X), 0, width - 1);
            int by = Math.Clamp((int)Math.Round(ball.Position.Y), 0, height - 1);
            buffer[by, bx] = 'O';
        }

        // Формирование кадра с информационной панелью справа
        var sb = new StringBuilder();
        sb.AppendLine($" СЧЁТ: {session.Score,-6} | ЖИЗНИ: {session.Lives} | [A/D] Движение | [S] Сохранить и выйти");
        sb.Append('╔').Append(new string('═', width)).Append("╦═══════════════════════════════╗").AppendLine();

        // Массив строк для легенды бонусов справа
        string[] legend = new string[]
        {
            " ЛЕГЕНДА БОНУСОВ:              ",
            " [E] - Расширить платформа     ",
            " [D] - Сузить платформа        ",
            " [S] - Замедлить мяч           ",
            " [F] - Ускорить мяч            ",
            " [M] - Разделить мяч (Multi)   ",
            " [+] - Дополнительная жизнь    ",
            "                               ",
            " УПРАВЛЕНИЕ:                   ",
            " A / D или Стрелки - Движение  ",
            " S - Сохранить и выйти         ",
            " ESC - Выход без сохранения    "
        };

        for (int y = 0; y < height; y++)
        {
            sb.Append('║');
            for (int x = 0; x < width; x++)
            {
                sb.Append(buffer[y, x]);
            }
            sb.Append('║');

            // Вывод строки легенды справа, если она есть для текущей высоты
            if (y < legend.Length)
            {
                sb.Append(legend[y]);
            }
            else
            {
                sb.Append(new string(' ', 31));
            }
            sb.Append('║').AppendLine();
        }

        sb.Append('╚').Append(new string('═', width)).Append("╩═══════════════════════════════╝").AppendLine();

        Console.SetCursorPosition(0, 0);
        Console.Write(sb.ToString());
    }

    private static void DrawFooterMessage(string message)
    {
        Console.SetCursorPosition(0, 28);
        Console.CursorVisible = true;
        Console.WriteLine(message);
    }
}