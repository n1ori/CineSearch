using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Repositories;

namespace TelegramBot.Controllers
{
    public class UpdateController
    {
        private readonly ITelegramBotClient _botClient;
        private readonly IMovieRepository _movieRepository;

        public UpdateController(ITelegramBotClient botClient, IMovieRepository movieRepository)
        {
            _botClient = botClient;
            _movieRepository = movieRepository;
        }

        public async Task HandleUpdateAsync(Update update)
        {
            if (update.Type == UpdateType.Message && update.Message?.Text != null)
            {
                await HandleMessageAsync(update.Message);
            }
            // ДОДАНО: Перевірка на null для callbackQuery, щоб прибрати варнінг
            else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
            {
                await HandleCallbackQueryAsync(update.CallbackQuery);
            }
        }

        private async Task HandleMessageAsync(Message message)
        {
            var chatId = message.Chat.Id;
            var messageText = message.Text ?? string.Empty; // Безпечне отримання тексту

            switch (messageText)
            {
                case "/start":
                case "Почати спочатку":
                case "Повернутися в меню":
                    await ShowMainMenu(chatId);
                    break;

                case "Випадковий фильм":
                case "Випадковий фільм":
                    var movie = await _movieRepository.GetRandomMovieAsync();

                    if (movie != null)
                    {
                        var text = $"🎥 *{movie.MovieName}* ({movie.ReleasedYear})\n\n" +
                                   $"⭐️ *Рейтинг IMDB:* {movie.ImdbRating}  |  " +
                                   $"⏱ *Тривалість:* {movie.Runtime}\n" +
                                   $"🎭 *Жанр:* {movie.Genre}\n" +
                                   $"🎬 *Режисер:* {movie.Director}\n" +
                                   $"👥 *У головних ролях:* {movie.Star1}, {movie.Star2}, {movie.Star3}\n\n" +
                                   $"📝 *Опис:* {movie.Overview}\n\n" +
                                   $"📊 *Збори:* {movie.Gross ?? "Немає даних"}";

                        var inlineKeyboard = new InlineKeyboardMarkup(new[]
                        {
                            new []
                            {
                                InlineKeyboardButton.WithCallbackData("Так, підійшло 👍", "reaction_yes"),
                                InlineKeyboardButton.WithCallbackData("Ні, не те 👎", "reaction_no")
                            }
                        });

                        await _botClient.SendTextMessageAsync(chatId, text, parseMode: ParseMode.Markdown, replyMarkup: inlineKeyboard);
                    }
                    else
                    {
                        await _botClient.SendTextMessageAsync(chatId, "❌ На жаль, не вдалося знайти жодного фільму в базі даних.");
                    }
                    break;

                case "Топ 100 за рейтингом":
                    var topMovies = (await _movieRepository.GetTop100Async())?.ToList();
                    if (topMovies != null && topMovies.Any())
                    {
                        // Частина 1: Фільми 1-50
                        var sb1 = new StringBuilder();
                        sb1.AppendLine("🏆 *Топ 100 фільмів за рейтингом IMDB (Частина 1/2):*");
                        sb1.AppendLine("━━━━━━━━━━━━━━━━━━━━");
                        
                        for (int i = 0; i < Math.Min(50, topMovies.Count); i++)
                        {
                            sb1.AppendLine($"{i + 1}. *{topMovies[i].MovieName}* ({topMovies[i].ReleasedYear}) — ⭐ *{topMovies[i].ImdbRating}*");
                        }
                        await _botClient.SendTextMessageAsync(chatId, sb1.ToString(), parseMode: ParseMode.Markdown);

                        // Частина 2: Фільми 51-100
                        if (topMovies.Count > 50)
                        {
                            var sb2 = new StringBuilder();
                            sb2.AppendLine("🏆 *Топ 100 фільмів за рейтингом IMDB (Частина 2/2):*");
                            sb2.AppendLine("━━━━━━━━━━━━━━━━━━━━");
                            
                            for (int i = 50; i < topMovies.Count; i++)
                            {
                                sb2.AppendLine($"{i + 1}. *{topMovies[i].MovieName}* ({topMovies[i].ReleasedYear}) — ⭐ *{topMovies[i].ImdbRating}*");
                            }
                            await _botClient.SendTextMessageAsync(chatId, sb2.ToString(), parseMode: ParseMode.Markdown);
                        }
                    }
                    else
                    {
                        await _botClient.SendTextMessageAsync(chatId, "❌ Не вдалося завантажити топ фільмів.");
                    }
                    break;

                case "Від А до Z":
                    var alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
                    var rows = new List<InlineKeyboardButton[]>();
                    var currentRow = new List<InlineKeyboardButton>();

                    foreach (var letter in alphabet)
                    {
                        currentRow.Add(InlineKeyboardButton.WithCallbackData(letter.ToString(), $"letter_{letter}"));
                        
                        if (currentRow.Count == 6)
                        {
                            rows.Add(currentRow.ToArray());
                            currentRow.Clear();
                        }
                    }
                    if (currentRow.Any()) rows.Add(currentRow.ToArray());

                    var alphabetKeyboard = new InlineKeyboardMarkup(rows);

                    await _botClient.SendTextMessageAsync(
                        chatId: chatId,
                        text: "🔤 *Оберіть першу літеру назви фільму (англійський алфавіт):*",
                        parseMode: ParseMode.Markdown,
                        replyMarkup: alphabetKeyboard
                    );
                    break;

                case "Фільтрація за жанрами":
                    var genreKeyboard = new InlineKeyboardMarkup(new[]
                    {
                        new[]
                        {
                            InlineKeyboardButton.WithCallbackData("🎬 Drama (Драма)", "genre_Drama"),
                            InlineKeyboardButton.WithCallbackData("😂 Comedy (Комедія)", "genre_Comedy")
                        },
                        new[]
                        {
                            InlineKeyboardButton.WithCallbackData("💥 Action (Бойовик)", "genre_Action"),
                            InlineKeyboardButton.WithCallbackData("🔍 Mystery (Детектив)", "genre_Mystery")
                        }
                    });

                    await _botClient.SendTextMessageAsync(
                        chatId: chatId,
                        text: "🔍 Оберіть один із популярних жанрів за допомогою кнопок або просто *напишіть* назву жанру текстом у чат (наприклад: `Sci-Fi`, `Romance`, `Thriller`):",
                        parseMode: ParseMode.Markdown,
                        replyMarkup: genreKeyboard
                    );
                    break;

                case "Написати відгук":
                    await _botClient.SendTextMessageAsync(chatId, "✍️ Будь ласка, напишіть ваш відгук одним повідомленням. Ми обов'язково його прочитаємо!");
                    break;

                default:
                    // ВИПРАВЛЕНО варнінг: передаємо гарантовано не-null рядок
                    var textGenreMovies = await _movieRepository.GetMoviesByGenreAsync(messageText);
                    
                    if (textGenreMovies != null && textGenreMovies.Any())
                    {
                        var sb = new StringBuilder();
                        sb.AppendLine($"🎭 *Результати пошуку за жанром \"{messageText}\":*");
                        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━");

                        int index = 1;
                        foreach (var m in textGenreMovies.Take(15))
                        {
                            sb.AppendLine($"{index}. *{m.MovieName}* ({m.ReleasedYear}) — ⭐ *{m.ImdbRating}*");
                            index++;
                        }

                        await _botClient.SendTextMessageAsync(chatId, sb.ToString(), parseMode: ParseMode.Markdown);
                    }
                    else
                    {
                        await _botClient.SendTextMessageAsync(chatId, "🤷‍♂️ Жанр не знайдено або команда не розпізнана. Будь ласка, скористайтеся кнопками головного меню.");
                    }
                    break;
            }
        }

        private async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery)
        {
            if (callbackQuery.Message == null || callbackQuery.Data == null) return;

            var chatId = callbackQuery.Message.Chat.Id;
            var messageId = callbackQuery.Message.MessageId;

            if (callbackQuery.Data.StartsWith("letter_"))
            {
                string selectedLetter = callbackQuery.Data.Replace("letter_", "");
                await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id);

                var moviesByLetter = await _movieRepository.GetAtoZAsync(selectedLetter);
                
                if (moviesByLetter != null && moviesByLetter.Any())
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"🔤 *Фільми, що починаються на літеру '{selectedLetter}':*");
                    sb.AppendLine("━━━━━━━━━━━━━━━━━━━━");

                    int index = 1;
                    foreach (var m in moviesByLetter.Take(25))
                    {
                        sb.AppendLine($"{index}. *{m.MovieName}* ({m.ReleasedYear}) — ⭐ *{m.ImdbRating}*");
                        index++;
                    }

                    await _botClient.SendTextMessageAsync(chatId, sb.ToString(), parseMode: ParseMode.Markdown);
                }
                else
                {
                    await _botClient.SendTextMessageAsync(chatId, $"❌ Фільмів, які починаються на літеру '{selectedLetter}', не знайдено.");
                }
                return;
            }

            if (callbackQuery.Data.StartsWith("genre_"))
            {
                string selectedGenre = callbackQuery.Data.Replace("genre_", "");
                await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id);

                var genreMovies = await _movieRepository.GetMoviesByGenreAsync(selectedGenre);
                if (genreMovies != null && genreMovies.Any())
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"🎭 *Кращі фільми в жанрі {selectedGenre}:*");
                    sb.AppendLine("━━━━━━━━━━━━━━━━━━━━");

                    int index = 1;
                    foreach (var m in genreMovies.Take(15))
                    {
                        sb.AppendLine($"{index}. *{m.MovieName}* ({m.ReleasedYear}) — ⭐ *{m.ImdbRating}*");
                        index++;
                    }

                    await _botClient.SendTextMessageAsync(chatId, sb.ToString(), parseMode: ParseMode.Markdown);
                }
                else
                {
                    await _botClient.SendTextMessageAsync(chatId, "❌ Фільмів у цьому жанрі не знайдено.");
                }
                return;
            }

            string responseText = "";

            if (callbackQuery.Data == "reaction_yes")
            {
                responseText = "Радий, що вам сподобався цей варіант! Приємного перегляду 🍿";
            }
            else if (callbackQuery.Data == "reaction_no")
            {
                responseText = "Шкода. Давайте спробуємо знайти щось інше! 🔄";
            }

            var replyKeyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "Повернутися в меню", "Почати спочатку" },
                new KeyboardButton[] { "Написати відгук" }
            })
            {
                ResizeKeyboard = true
            };

            await _botClient.EditMessageReplyMarkupAsync(chatId, messageId, replyMarkup: null);
            // ВИПРАВЛЕНО ПОМИЛКУ ТУТ: було replyKeyboard: replyKeyboard стало replyMarkup: replyKeyboard
            await _botClient.SendTextMessageAsync(chatId, responseText, replyMarkup: replyKeyboard);
            await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id);
        }

        private async Task ShowMainMenu(long chatId)
        {
            var replyKeyboardMarkup = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "Топ 100 за рейтингом", "Від А до Z" },
                new KeyboardButton[] { "Випадковий фільм", "Фільтрація за жанрами" }
            })
            {
                ResizeKeyboard = true
            };

            await _botClient.SendTextMessageAsync(
                chatId: chatId,
                text: "Головне меню. Оберіть, як ви хочете знайти фільм:",
                replyMarkup: replyKeyboardMarkup
            );
        }
    }
}