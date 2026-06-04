namespace Project_2
{
    public class UserStats
    {
        public long ChatId { get; set; }
        public string JoinsAt { get; set; } // Дата приєднання
        public int SearchCount { get; set; } // Всього пошуків
        public int YesCount { get; set; }   // Правильні (Так)
        public int NoCount { get; set; }    // Неправильні (Ні)
    }
}