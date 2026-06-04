using System;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Polling;
using TelegramBot.Controllers;

namespace TelegramBot.Services
{
    public class BotService
    {
        private readonly ITelegramBotClient _botClient;
        private readonly UpdateController _updateController;

        // Тепер конструктор приймає інтерфейс, який DI-контейнер вже знає
        public BotService(ITelegramBotClient botClient, UpdateController updateController)
        {
            _botClient = botClient;
            _updateController = updateController;
        }

        public void Start()
        {
            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = { } 
            };

            _botClient.StartReceiving(
                (client, update, token) => _updateController.HandleUpdateAsync(update),
                (client, exception, token) => Task.CompletedTask,
                receiverOptions
            );

            Console.WriteLine("Бот запущений...");
        }
    }
}