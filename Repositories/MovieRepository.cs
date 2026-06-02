using Dapper;
using Microsoft.Data.Sqlite;
using System.Collections.Generic;
using System.Threading.Tasks;
using TelegramBot.Entities;

namespace TelegramBot.Repositories
{
    public class MovieRepository : IMovieRepository
    {
        private readonly string _connectionString;

        public MovieRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<Movie> GetRandomMovieAsync()
        {
            using var connection = new SqliteConnection(_connectionString);
            var query = "SELECT * FROM movies ORDER BY RANDOM() LIMIT 1;";
            return await connection.QueryFirstOrDefaultAsync<Movie>(query);
        }

        public async Task<IEnumerable<Movie>> GetTop100Async()
        {
            using var connection = new SqliteConnection(_connectionString);
            // Запит чесно витягує всі 100 фільмів
            var query = "SELECT * FROM movies ORDER BY imdb_rating DESC LIMIT 100;";
            return await connection.QueryAsync<Movie>(query);
        }

        public async Task<IEnumerable<Movie>> GetAtoZAsync(string letter)
        {
            using var connection = new SqliteConnection(_connectionString);
            // Шукаємо фільми, що починаються на обрану літеру (наприклад, 'A%')
            var query = "SELECT * FROM movies WHERE movie_name LIKE @Letter ORDER BY movie_name ASC LIMIT 30;";
            return await connection.QueryAsync<Movie>(query, new { Letter = $"{letter}%" });
        }

        public async Task<IEnumerable<Movie>> GetMoviesByGenreAsync(string genre)
        {
            using var connection = new SqliteConnection(_connectionString);
            var query = "SELECT * FROM movies WHERE genre LIKE @Genre ORDER BY imdb_rating DESC LIMIT 15;";
            return await connection.QueryAsync<Movie>(query, new { Genre = $"%{genre}%" });
        }
    }
}