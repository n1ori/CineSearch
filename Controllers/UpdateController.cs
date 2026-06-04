using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Net;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Repositories;
using Project_2;


namespace TelegramBot.Controllers
{
    public class UpdateController
    {
        private readonly string _connectionString;
        // Додаємо семафор для синхронізації записів (дозволяє лише одному потоку писати в БД)
        private static readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
        private readonly ITelegramBotClient _botClient;
        private readonly IMovieRepository _movieRepository;
        private readonly ConcurrentDictionary<long, List<Movie>> _searchCache = new();
        private readonly ConcurrentDictionary<long, string> _userStates = new();

        private static readonly ReplyKeyboardMarkup _returnMenuKeyboard = new(new[]
        {
            new KeyboardButton[] { "Return to menu" }
        }) { ResizeKeyboard = true };

        private static readonly ReplyKeyboardMarkup _yesNoKeyboard = new(new[]
        {
            new KeyboardButton[] { "Yes", "No" }
        }) { ResizeKeyboard = true };

        // ОБ'ЄДНАНИЙ КОНСТРУКТОР
        public UpdateController(IMovieRepository movieRepository, ITelegramBotClient botClient)
{
    _movieRepository = movieRepository;
    _botClient = botClient;
}

        public async Task HandleUpdateAsync(Update update)
        {
            if (update.Type == UpdateType.Message && update.Message?.Text != null)
            {
                await HandleMessageAsync(update.Message);
            }
            else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
            {
                await HandleCallbackQueryAsync(update.CallbackQuery);
            }
        }
        
        private async Task HandleMessageAsync(Message message)
        {
            var chatId = message.Chat.Id;
            var messageText = message.Text?.Trim() ?? string.Empty;

            _userStates.TryGetValue(chatId, out var currentState);

            var mainCommands = new[] { "/start", "Return to menu", "🔍 Search by title", "🎲 Random movie", "🏆 Top 100 by rating", "🔤 From A to Z", "🎭 Genre filter", "👤 My profile" };

            if (currentState == "waiting_for_movie_number")
            {
                if (mainCommands.Contains(messageText))
                {
                    _userStates.TryRemove(chatId, out _);
                    _searchCache.TryRemove(chatId, out _);
                }
                else if (int.TryParse(messageText, out int number) && _searchCache.TryGetValue(chatId, out var movies))
                {
                    if (number > 0 && number <= movies.Count)
                    {
                        var baseMovie = movies[number - 1];
                        var m = await _movieRepository.GetMovieByIdAsync(baseMovie.PosterIndex);
                        
                        if (m != null)
                        {
                            string caption = $"🎬 <b>{m.MovieName}</b> ({m.ReleasedYear})\n\n" +
                                             $"⭐ <b>Rating:</b> {m.ImdbRating}\n" +
                                             $"🎭 <b>Genre:</b> {m.Genre}\n" +
                                             $"👤 <b>Director:</b> {m.Director}\n" +
                                             $"👥 <b>Actors:</b> {m.Star1}, {m.Star2}, {m.Star3}, {m.Star4}\n\n" +
                                             $"📝 <b>Overview:</b> {m.Overview}\n" +
                                             $"📊 <b>Gross $:</b> {m.Gross}";

                            await SendMovieWithPhotoAsync(chatId, m, caption);
                            await _botClient.SendTextMessageAsync(chatId, "Did you like this movie?", replyMarkup: _yesNoKeyboard);
                            
                            _userStates[chatId] = "waiting_for_like_dislike";
                            _searchCache.TryRemove(chatId, out _);
                            return;
                        }
                        else
                        {
                            await _botClient.SendTextMessageAsync(chatId, "❌ Error: Could not load movie details.");
                            return;
                        }
                    }
                    else
                    {
                        await _botClient.SendTextMessageAsync(chatId, $"❌ Invalid number. Enter a number from 1 to {movies.Count}.");
                        return;
                    }
                }
            }

            if (_userStates.TryGetValue(chatId, out var stateLike) && stateLike == "waiting_for_like_dislike")
            {
                if (messageText == "Yes")
                {
                    await _movieRepository.UpdateUserStatsAsync(chatId, "yes");
                    await _botClient.SendTextMessageAsync(chatId, "Glad you liked it! ✅", replyMarkup: _returnMenuKeyboard);
                }
                else if (messageText == "No")
                {
                    await _movieRepository.UpdateUserStatsAsync(chatId, "no");
                    await _botClient.SendTextMessageAsync(chatId, "Understood, let's look for something else. ❌", replyMarkup: _returnMenuKeyboard);
                }
                _userStates.TryRemove(chatId, out _);
                return;
            }

            if (_userStates.TryGetValue(chatId, out var stateName) && stateName == "waiting_for_movie_name")
            {
                if (messageText == "❌ Cancel search" || mainCommands.Contains(messageText))
                {
                    _userStates.TryRemove(chatId, out _);
                    if (messageText == "❌ Cancel search")
                    {
                        await ShowMainMenu(chatId);
                        return;
                    }
                }
                else
                {
                    _userStates.TryRemove(chatId, out _);
                    await ProcessMovieSearchAsync(chatId, messageText);
                    return;
                }
            }

            switch (messageText)
            {
                case "/start":
                case "Start over":
                case "Return to menu":
                    await ShowMainMenu(chatId);
                    break;

                case "🔍 Search by title":
                    _userStates[chatId] = "waiting_for_movie_name";
                    var cancelKeyboard = new ReplyKeyboardMarkup(new[] { new KeyboardButton[] { new KeyboardButton("❌ Cancel search") } }) { ResizeKeyboard = true };
                    await _botClient.SendTextMessageAsync(chatId, "🎬 <b>Enter the movie title or part of it:</b>", parseMode: ParseMode.Html, replyMarkup: cancelKeyboard);
                    break;

                case "🎲 Random movie":
                    var movie = await _movieRepository.GetRandomMovieAsync();
                    if (movie != null)
                    {
                        var text = $"🎥 <b>{Escape(movie.MovieName)}</b> ({movie.ReleasedYear})\n\n⭐️ <b>IMDB Rating:</b> {movie.ImdbRating}\n🎭 <b>Genre:</b> {Escape(movie.Genre)}\n📝 <b>Overview:</b> {Escape(movie.Overview)}\n📊 <b>Gross $:</b> {Escape(movie.Gross ?? "N/A")}";
                        var inlineKeyboard = new InlineKeyboardMarkup(new[] { new [] { InlineKeyboardButton.WithCallbackData("Yes, looks good 👍", "reaction_yes"), InlineKeyboardButton.WithCallbackData("No, not that 👎", "reaction_no") } });
                        await _movieRepository.UpdateUserStatsAsync(chatId, "search");
                        await SendMovieWithPhotoAsync(chatId, movie, text, inlineKeyboard);
                    }
                    else { await _botClient.SendTextMessageAsync(chatId, "❌ Unfortunately, no movies were found."); }
                    break;

                case "🏆 Top 100 by rating":
                    var topMovies = (await _movieRepository.GetTop100MoviesAsync())?.ToList();
                    if (topMovies != null && topMovies.Any()) await ShowPagedListAsync(chatId, topMovies, "🏆 Top 100 by rating:");
                    else await _botClient.SendTextMessageAsync(chatId, "❌ Failed to load top movies.", replyMarkup: _returnMenuKeyboard);
                    break;

                case "🔤 From A to Z":
                    var alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
                    var rows = new List<InlineKeyboardButton[]>();
                    var currentRow = new List<InlineKeyboardButton>();
                    foreach (var letter in alphabet)
                    {
                        currentRow.Add(InlineKeyboardButton.WithCallbackData(letter.ToString(), $"letter_{letter}"));
                        if (currentRow.Count == 6) { rows.Add(currentRow.ToArray()); currentRow.Clear(); }
                    }
                    if (currentRow.Any()) rows.Add(currentRow.ToArray());
                    await _botClient.SendTextMessageAsync(chatId, "🔤 <b>Select the first letter of the movie title:</b>", parseMode: ParseMode.Html, replyMarkup: new InlineKeyboardMarkup(rows));
                    break;

                case "🎭 Genre filter":
                    var genreKeyboard = new InlineKeyboardMarkup(new[]
                    {
                        new[] { InlineKeyboardButton.WithCallbackData("💥 Action", "genre_Action"), InlineKeyboardButton.WithCallbackData("🗺️ Adventure", "genre_Adventure") },
                        new[] { InlineKeyboardButton.WithCallbackData("🧸 Animation", "genre_Animation"), InlineKeyboardButton.WithCallbackData("📚 Biography", "genre_Biography") },
                        new[] { InlineKeyboardButton.WithCallbackData("😂 Comedy", "genre_Comedy"), InlineKeyboardButton.WithCallbackData("🔫 Crime", "genre_Crime") },
                        new[] { InlineKeyboardButton.WithCallbackData("🎭 Drama", "genre_Drama"), InlineKeyboardButton.WithCallbackData("👨‍👩‍👧‍👦 Family", "genre_Family") },
                        new[] { InlineKeyboardButton.WithCallbackData("🔮 Fantasy", "genre_Fantasy"), InlineKeyboardButton.WithCallbackData("🕶️ Film-Noir", "genre_Film-Noir") },
                        new[] { InlineKeyboardButton.WithCallbackData("📜 History", "genre_History"), InlineKeyboardButton.WithCallbackData("👻 Horror", "genre_Horror") },
                        new[] { InlineKeyboardButton.WithCallbackData("🎵 Music", "genre_Music"), InlineKeyboardButton.WithCallbackData("🎶 Musical", "genre_Musical") },
                        new[] { InlineKeyboardButton.WithCallbackData("🔍 Mystery", "genre_Mystery"), InlineKeyboardButton.WithCallbackData("💖 Romance", "genre_Romance") },
                        new[] { InlineKeyboardButton.WithCallbackData("🚀 Sci-Fi", "genre_Sci-Fi"), InlineKeyboardButton.WithCallbackData("🏆 Sport", "genre_Sport") },
                        new[] { InlineKeyboardButton.WithCallbackData("😱 Thriller", "genre_Thriller"), InlineKeyboardButton.WithCallbackData("🪖 War", "genre_War") },
                        new[] { InlineKeyboardButton.WithCallbackData("🤠 Western", "genre_Western") }
                    });
                    await _botClient.SendTextMessageAsync(chatId, "🔍 <b>Select a genre:</b>", parseMode: ParseMode.Html, replyMarkup: genreKeyboard);
                    break;

                case "👤 My profile":
                    var stats = await _movieRepository.GetUserStatsAsync(chatId);
                    var displayStats = stats ?? new UserStats { JoinsAt = "Not active yet", SearchCount = 0, YesCount = 0, NoCount = 0 };
                    string profileText = $"👤 <b>Your profile:</b>\n\n📅 <b>Joined:</b> {displayStats.JoinsAt}\n🔍 <b>Total searches:</b> {displayStats.SearchCount}\n👍 <b>Liked:</b> {displayStats.YesCount}\n👎 <b>Disliked:</b> {displayStats.NoCount}";
                    var profileKeyboard = new InlineKeyboardMarkup(new[] { new[] { InlineKeyboardButton.WithUrl("💬 Contact developer", "https://t.me/nioreri") } });
                    await _botClient.SendTextMessageAsync(chatId, profileText, parseMode: ParseMode.Html, replyMarkup: profileKeyboard);
                    break;
            }
        }

        private async Task SendMovieWithPhotoAsync(long chatId, Movie movie, string caption, InlineKeyboardMarkup? inlineKeyboard = null)
        {
            string folderPath = @"D:\Desktop\Project_2\original";
            string photoPath = Path.Combine(folderPath, $"{movie.PosterIndex:D3}.jpg");
            IReplyMarkup finalKeyboard = (inlineKeyboard as IReplyMarkup) ?? _returnMenuKeyboard;
            if (System.IO.File.Exists(photoPath))
            {
                using var stream = System.IO.File.OpenRead(photoPath);
                await _botClient.SendPhotoAsync(chatId, InputFile.FromStream(stream), caption: caption, parseMode: ParseMode.Html, replyMarkup: finalKeyboard);
            }
            else await _botClient.SendTextMessageAsync(chatId, caption, parseMode: ParseMode.Html, replyMarkup: finalKeyboard);
        }

        private async Task ProcessMovieSearchAsync(long chatId, string movieQuery)
        {
            var movies = (await _movieRepository.GetMoviesByNameAsync(movieQuery)).ToList();
            await ShowPagedListAsync(chatId, movies, $"Search results for \"{WebUtility.HtmlEncode(movieQuery)}\":");
        }

        private async Task ShowPagedListAsync(long chatId, List<Movie> movies, string header)
        {
            if (movies == null || !movies.Any()) { await _botClient.SendTextMessageAsync(chatId, "❌ No movies found.", replyMarkup: _returnMenuKeyboard); return; }
            await _movieRepository.UpdateUserStatsAsync(chatId, "search");
            _searchCache[chatId] = movies;
            var sb = new StringBuilder($"<b>{header}</b>\n━━━━━━━━━━━━━━━━━━━━\n\n");
            for (int i = 0; i < Math.Min(movies.Count, 100); i++) sb.AppendLine($"{i + 1}. {WebUtility.HtmlEncode(movies[i].MovieName)} ({movies[i].ReleasedYear}) — ⭐️ {movies[i].ImdbRating}");
            sb.AppendLine($"\n🔢 <b>Enter movie number (1-{Math.Min(movies.Count, 100)}):</b>");
            await _botClient.SendTextMessageAsync(chatId, sb.ToString(), parseMode: ParseMode.Html, replyMarkup: _returnMenuKeyboard);
            _userStates[chatId] = "waiting_for_movie_number";
        }

        public async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery)
        {
            if (callbackQuery.Message is not Message message || callbackQuery.Data == null) return;
            var chatId = message.Chat.Id;
            var messageId = message.MessageId;
            if (callbackQuery.Data.StartsWith("letter_"))
            {
                string selectedLetter = callbackQuery.Data.Replace("letter_", "");
                await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id);
                var movies = (await _movieRepository.GetAtoZAsync(selectedLetter))?.ToList();
                if (movies != null && movies.Any()) await ShowPagedListAsync(chatId, movies, $"🔤 Movies starting with '{selectedLetter}':");
                else await _botClient.SendTextMessageAsync(chatId, $"❌ No movies found.", replyMarkup: _returnMenuKeyboard);
            }
            else if (callbackQuery.Data.StartsWith("genre_"))
            {
                string selectedGenre = callbackQuery.Data.Replace("genre_", "");
                await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id);
                var movies = (await _movieRepository.GetMoviesByGenreAsync(selectedGenre))?.ToList();
                if (movies != null && movies.Any()) await ShowPagedListAsync(chatId, movies, $"🎭 Movies in {selectedGenre} genre:");
                else await _botClient.SendTextMessageAsync(chatId, "❌ No movies found.", replyMarkup: _returnMenuKeyboard);
            }
            else if (callbackQuery.Data == "reaction_yes" || callbackQuery.Data == "reaction_no")
            {
                string action = (callbackQuery.Data == "reaction_yes") ? "yes" : "no";
                await _movieRepository.UpdateUserStatsAsync(chatId, action);
                await _botClient.EditMessageReplyMarkupAsync(chatId, messageId, replyMarkup: null);
                await _botClient.SendTextMessageAsync(chatId, action == "yes" ? "Glad you liked it! 🍿" : "Too bad. Let's try something else! 🔄", replyMarkup: _returnMenuKeyboard);
                await _botClient.AnswerCallbackQueryAsync(callbackQuery.Id);
            }
        }

        public async Task ShowMainMenu(long chatId)
        {
            var replyKeyboardMarkup = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "🔍 Search by title", "🎲 Random movie" },
                new KeyboardButton[] { "🏆 Top 100 by rating", "🔤 From A to Z" },
                new KeyboardButton[] { "🎭 Genre filter", "👤 My profile" }
            }) { ResizeKeyboard = true };
            await _botClient.SendTextMessageAsync(chatId, "🎬 <b>Main menu.</b>\n\nChoose a search method:", parseMode: ParseMode.Html, replyMarkup: replyKeyboardMarkup);
        }

        private static string Escape(string? input) => string.IsNullOrEmpty(input) ? string.Empty : WebUtility.HtmlEncode(input);
    }
}