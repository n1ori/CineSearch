using System.Collections.Generic;
using System.Threading.Tasks;
using Project_2;

namespace TelegramBot.Repositories
{
    public interface IMovieRepository
    {
        Task<Movie?> GetRandomMovieAsync();
        Task<Movie?> GetMovieByIdAsync(int id);
        
        // Залишаємо лише один правильний метод для Топ-100
        Task<IEnumerable<Movie>> GetTop100MoviesAsync();
        
        Task<IEnumerable<Movie>> GetAtoZAsync(string letter);
        Task<IEnumerable<Movie>> GetMoviesByGenreAsync(string genre);
        Task<IEnumerable<Movie>> GetMoviesByNameAsync(string name);
        Task UpdateUserStatsAsync(long chatId, string action);
        Task<UserStats?> GetUserStatsAsync(long chatId);
    }
}