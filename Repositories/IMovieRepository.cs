using System.Collections.Generic;
using System.Threading.Tasks;
using TelegramBot.Entities;

namespace TelegramBot.Repositories
{
    public interface IMovieRepository
    {
        Task<Movie> GetRandomMovieAsync();
        Task<IEnumerable<Movie>> GetTop100Async();
        Task<IEnumerable<Movie>> GetAtoZAsync(string letter);
        Task<IEnumerable<Movie>> GetMoviesByGenreAsync(string genre);
    }
}