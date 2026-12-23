namespace Game.Core
{
    /// <summary>
    /// Настройки заезда, выбранные в меню. Хранятся в памяти между сценами.
    /// </summary>
    public static class GameSettings
    {
        public static int Laps = 3;
        public static int Opponents = 3;
        public static float Difficulty = 0.5f;
        public static string PlayerCarId = "default";
        public static float CountdownSeconds = 3f;

        public static readonly float[] DifficultyLevels = { 0.3f, 0.6f, 0.9f };
        public static readonly string[] DifficultyNames = { "Лёгкая", "Средняя", "Сложная" };

        public static void ResetToDefaults()
        {
            Laps = 3;
            Opponents = 3;
            Difficulty = 0.5f;
            PlayerCarId = "default";
            CountdownSeconds = 3f;
        }
    }
}