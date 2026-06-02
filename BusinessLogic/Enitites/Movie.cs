namespace TelegramBot.Entities
{
    public class Movie
    {
        public int Id { get; set; } 
        
        // Знак '?' дозволяє полям бути null, що прибере попередження (warnings)
        public string? PosterIndex { get; set; }
        public string? MovieName { get; set; }
        public string? ReleasedYear { get; set; }
        public string? Certificate { get; set; }
        public string? Runtime { get; set; }
        public string? Genre { get; set; }
        public double ImdbRating { get; set; }
        public string? Overview { get; set; }
        public int? MetaScore { get; set; }
        public string? Director { get; set; }
        public string? Star1 { get; set; }
        public string? Star2 { get; set; }
        public string? Star3 { get; set; }
        public string? Star4 { get; set; }
        public long NoOfVotes { get; set; }
        public string? Gross { get; set; }
    }
}