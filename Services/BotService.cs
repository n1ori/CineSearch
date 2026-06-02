using Telegram.Bot;
using Telegram.Bot.Polling;
using TelegramBot.Controllers;

namespace TelegramBot.Services
{
    public class BotService
    {
        private readonly ITelegramBotClient _botClient;
        private readonly UpdateController _updateController;

        public BotService(string token, UpdateController updateController)
        {
            _botClient = new TelegramBotClient(token);
            _updateController = updateController;
        }

        public void Start()
        {
            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = { } // Отримувати всі типи оновлень
            };

            _botClient.StartReceiving(
                (client, update, token) => _updateController.HandleUpdateAsync(update),
                (client, exception, token) => Task.CompletedTask, // Тут має бути логування помилок
                receiverOptions
            );

            Console.WriteLine("Бот запущений...");
            Console.ReadLine();
        }
    }
}