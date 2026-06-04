using Dapper;
using Microsoft.Data.Sqlite;
using System.Collections.Generic;
using System.Threading.Tasks;
using Project_2;
using System;
using System.Threading;

namespace TelegramBot.Repositories
{
    public class MovieRepository : IMovieRepository
    {
        private readonly string _connectionString;

        public MovieRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<Movie?> GetRandomMovieAsync()
        {
            using var connection = new SqliteConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<Movie>(
                "SELECT *, poster_index AS PosterIndex FROM movies ORDER BY RANDOM() LIMIT 1;");
        }

        public async Task<Movie?> GetMovieByIdAsync(int id)
        {
            using var connection = new SqliteConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<Movie>(
                "SELECT *, poster_index AS PosterIndex FROM movies WHERE poster_index = @Id;", new { Id = id });
        }

        public async Task<IEnumerable<Movie>> GetTop100MoviesAsync()
        {
            using var connection = new SqliteConnection(_connectionString);
            // Додано AS PosterIndex для стандартизації
            return await connection.QueryAsync<Movie>(
                "SELECT *, poster_index AS PosterIndex FROM movies ORDER BY imdb_rating DESC LIMIT 100;");
        }

       public async Task<IEnumerable<Movie>> GetAtoZAsync(string letter)
{
    using var connection = new SqliteConnection(_connectionString);
    return await connection.QueryAsync<Movie>(
        "SELECT *, poster_index AS PosterIndex FROM movies WHERE movie_name LIKE @Letter ORDER BY movie_name ASC LIMIT 100", 
        new { Letter = $"{letter}%" });
}

        public async Task<IEnumerable<Movie>> GetMoviesByGenreAsync(string genre)
        {
            using var connection = new SqliteConnection(_connectionString);
            return await connection.QueryAsync<Movie>(
                "SELECT *, poster_index AS PosterIndex FROM movies WHERE genre LIKE @Genre ORDER BY imdb_rating DESC LIMIT 100;", 
                new { Genre = $"%{genre}%" });
        }

        public async Task<IEnumerable<Movie>> GetMoviesByNameAsync(string name)
        {
            using var connection = new SqliteConnection(_connectionString);
            var query = @"SELECT *, poster_index AS PosterIndex FROM movies WHERE movie_name LIKE @SearchParam ORDER BY imdb_rating DESC LIMIT 100;";
            return await connection.QueryAsync<Movie>(query, new { SearchParam = $"%{name}%" });
        }

        public async Task UpdateUserStatsAsync(long chatId, string action)
{
    Console.WriteLine($"[DEBUG] Спроба оновити статистику: ChatID={chatId}, Action={action}");
    try
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var sql = @"
            INSERT INTO user_stats (chat_id, joins_at, search_count, yes_count, no_count)
            VALUES (@chatId, @now, 0, 0, 0)
            ON CONFLICT(chat_id) DO UPDATE SET
                search_count = search_count + (CASE WHEN @action = 'search' THEN 1 ELSE 0 END),
                yes_count = yes_count + (CASE WHEN @action = 'yes' THEN 1 ELSE 0 END),
                no_count = no_count + (CASE WHEN @action = 'no' THEN 1 ELSE 0 END);";

        var rowsAffected = await connection.ExecuteAsync(sql, new { 
            chatId, 
            action, 
            now = DateTime.Now.ToString("dd.MM.yyyy HH:mm") 
        });

        Console.WriteLine($"[DEBUG] SQL виконано. Рядків оновлено: {rowsAffected}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[CRITICAL ERROR] База даних не оновилася: {ex.Message}");
    }
}

        public async Task<UserStats?> GetUserStatsAsync(long chatId)
        {
            using var connection = new SqliteConnection(_connectionString);
            var sql = @"SELECT chat_id as ChatId, joins_at as JoinsAt, search_count as SearchCount, 
                               yes_count as YesCount, no_count as NoCount 
                        FROM user_stats WHERE chat_id = @chatId";
            var stats = await connection.QueryFirstOrDefaultAsync<UserStats>(sql, new { chatId });
            return stats ?? new UserStats { JoinsAt = "Невідомо", SearchCount = 0, YesCount = 0, NoCount = 0 };
        }
    }
}