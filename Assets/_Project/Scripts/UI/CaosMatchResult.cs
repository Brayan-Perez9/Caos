using UnityEngine;

namespace Caos.UI
{
    /// <summary>
    /// Instantánea del rendimiento de una partida. La rellena el director al
    /// terminar y la pantalla de resultados solo la lee: nadie más calcula
    /// el puntaje ni escribe el récord.
    /// </summary>
    public sealed class CaosMatchResult
    {
        public string Mode;
        public bool Victory;
        public string Reason;
        public float Elapsed;
        public int Kills;
        public int Deaths;
        public float DamageDealt;
        public float DamageTaken;
        public int Coins;
        public int RoomsCleared;
        public int TotalRooms;
        public int BossesDefeated;
        public int BossesTotal;
        public string Objectives;
        public string Loadout;
        public string Seed;
        public bool NetworkGame;

        public int Score;
        public string Grade;
        public int BestScore;
        public bool NewRecord;

        const string BestKeyPrefix = "Caos.Results.Best.";

        /// <summary>Mejor puntaje guardado para un modo, sin crear un resultado.</summary>
        public static int GetBestScore(string mode)
        {
            string key = BestKeyPrefix + (string.IsNullOrEmpty(mode) ? "Arena" : mode);
            return PlayerPrefs.GetInt(key, 0);
        }

        /// <summary>Cierra el resultado: calcula puntaje, nota y récord.</summary>
        public void Finish()
        {
            Score = ComputeScore(this);
            Grade = GradeFor(Score);

            string key = BestKeyPrefix + (string.IsNullOrEmpty(Mode) ? "Arena" : Mode);
            BestScore = PlayerPrefs.GetInt(key, 0);
            NewRecord = Score > BestScore;
            if (NewRecord)
            {
                BestScore = Score;
                PlayerPrefs.SetInt(key, Score);
                PlayerPrefs.Save();
            }
        }

        public static int ComputeScore(CaosMatchResult result)
        {
            if (result == null) return 0;

            int score = result.Kills * 120 +
                        result.BossesDefeated * 900 +
                        result.RoomsCleared * 250 +
                        result.Coins * 12;
            score += Mathf.RoundToInt(result.DamageDealt * 0.35f);
            score -= Mathf.RoundToInt(result.DamageTaken * 0.20f);
            score -= result.Deaths * 400;
            if (result.NetworkGame) score += 250;
            if (result.Victory)
                score += 2000 + Mathf.Max(0, Mathf.RoundToInt(600f - result.Elapsed * 2f));

            return Mathf.Max(0, score);
        }

        public static string GradeFor(int score)
        {
            if (score >= 9000) return "S";
            if (score >= 6000) return "A";
            if (score >= 3500) return "B";
            if (score >= 1800) return "C";
            return "D";
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60:00}:{total % 60:00}";
        }
    }
}
