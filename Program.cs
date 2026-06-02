using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Telegram.Bot;
using TelegramBot.Controllers;
using TelegramBot.Repositories;
using TelegramBot.Services;

namespace TelegramBot
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            // Налаштування Dapper для маппінгу полів зі snake_case (movie_name -> MovieName)
            Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

            // Налаштування кодування консолі для коректного відображення українського тексту в Windows 11
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            
            Console.WriteLine("=== Запуск фільмового Telegram бота ===");

            // 1. Завантаження конфігурації з папки Properties
            IConfiguration configuration;
            try
            {
                configuration = new ConfigurationBuilder()
                    .SetBasePath(Directory.GetCurrentDirectory())
                    .AddJsonFile("Properties/appsettings.json", optional: false, reloadOnChange: true) // Вказано правильний шлях
                    .Build();
            }
            catch (FileNotFoundException)
            {
                Console.WriteLine("Помилка: Файл appsettings.json не знайдено у папці Properties!");
                return;
            }

            // Використовуємо string?, щоб уникнути попереджень компілятора щодо Nullable-типів
            string? botToken = configuration["BotConfiguration:BotToken"];
            string? connectionString = configuration["ConnectionStrings:DefaultConnection"];

            // Перевірка наявності токена
            if (string.IsNullOrEmpty(botToken) || botToken == "ВАШ_ТОКЕН_ТЕЛЕГРАМ_БОТА")
            {
                Console.WriteLine("Помилка: Будь ласка, вкажіть дійсний BotToken у файлі Properties/appsettings.json.");
                return;
            }

            // Перевірка наявності рядка підключення
            if (string.IsNullOrEmpty(connectionString))
            {
                Console.WriteLine("Помилка: Рядок підключення до БД відсутній у файлі Properties/appsettings.json.");
                return;
            }

            Console.WriteLine("Налаштування бази даних та сервісів...");

            try
            {
                // 2. Ініціалізація клієнта Telegram
                var botClient = new TelegramBotClient(botToken);

                // 3. Зв'язування шарів архітектури (Dependency Injection вручну)
                // Репозиторій (доступ до БД project.sqlite)
                IMovieRepository movieRepository = new MovieRepository(connectionString);

                // Контролер (бізнес-逻辑а обробки повідомлень та кнопок реакцій)
                var updateController = new UpdateController(botClient, movieRepository);

                // Сервіс бота (керування життєвим циклом та отриманням оновлень)
                var botService = new BotService(botToken, updateController);

                // 4. Запуск бота
                botService.Start();
                
                Console.WriteLine("Бот успішно запущений та готовий до роботи.");
                Console.WriteLine("Натисніть Enter у консолі для завершення роботи додатка...");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Критична помилка під час роботи бота: {ex.Message}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Деталі: {ex.InnerException.Message}");
                }
            }
        }
    }
}