using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection; // Обов'язково для DI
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
            // Налаштування Dapper
            Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

            // Налаштування консолі
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            
            Console.WriteLine("=== Запуск фільмового Telegram бота ===");

            // 1. Завантаження конфігурації
            IConfiguration configuration;
            try
            {
                configuration = new ConfigurationBuilder()
                    .SetBasePath(Directory.GetCurrentDirectory())
                    .AddJsonFile("Properties/appsettings.json", optional: false, reloadOnChange: true)
                    .Build();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Помилка завантаження конфігурації: {ex.Message}");
                return;
            }

            string? botToken = configuration["BotConfiguration:BotToken"];
            string? connectionString = configuration["ConnectionStrings:DefaultConnection"];

            if (string.IsNullOrEmpty(botToken) || botToken == "ВАШ_ТОКЕН_ТЕЛЕГРАМ_БОТА")
            {
                Console.WriteLine("Помилка: Вкажіть дійсний BotToken у файлі Properties/appsettings.json.");
                return;
            }

            if (string.IsNullOrEmpty(connectionString))
            {
                Console.WriteLine("Помилка: Рядок підключення до БД відсутній.");
                return;
            }

            Console.WriteLine("Налаштування сервісів (Dependency Injection)...");

            try
            {
                // 2. Реєстрація сервісів (DI контейнер)
                var services = new ServiceCollection();

                // Реєструємо залежності як Singleton або Transient
                services.AddSingleton<ITelegramBotClient>(new TelegramBotClient(botToken));
                services.AddSingleton<IMovieRepository>(new MovieRepository(connectionString));
                services.AddSingleton<UpdateController>();
                services.AddSingleton<BotService>();

                // 3. Побудова провайдера
                var serviceProvider = services.BuildServiceProvider();

                // 4. Отримання сервісу бота
                // Контейнер автоматично створить UpdateController та передасть у нього репозиторій і клієнт
                var botService = serviceProvider.GetRequiredService<BotService>();

                // 5. Запуск
                botService.Start();
                
                Console.WriteLine("Бот успішно запущений та готовий до роботи.");
                Console.WriteLine("Натисніть Enter для виходу...");
                Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Критична помилка під час роботи: {ex.Message}");
                if (ex.InnerException != null)
                {
                    Console.WriteLine($"Деталі: {ex.InnerException.Message}");
                }
            }
        }
    }
}