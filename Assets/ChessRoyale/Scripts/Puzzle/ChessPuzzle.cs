using System;
using System.Collections.Generic;
using ChessRoyale.AI;
using UnityEngine;

namespace ChessRoyale.Puzzle
{
    // One "mate in N" puzzle from the Lichess puzzle database (CC0, https://database.lichess.org/#puzzles).
    //
    // Lichess stores the position BEFORE the opponent's last move. Moves[0] is that opponent move; the
    // player then answers with Moves[1], the opponent replies with Moves[2], and so on until checkmate.
    public sealed class ChessPuzzle
    {
        public string Id;
        public string Fen;
        public string[] Moves;
        public int Rating;
        public string Themes;

        // The side to move in the FEN plays Moves[0]; the player is the other side.
        public ChessPieceColor PlayerColor =>
            Fen.Split(' ').Length > 1 && Fen.Split(' ')[1] == "b" ? ChessPieceColor.White : ChessPieceColor.Black;

        // Moves = 1 opponent move + (N player moves and N - 1 replies) = 2N.
        public int MateIn => Mathf.Max(1, Moves.Length / 2);

        public EngineMove MoveAt(int index)
        {
            string uci = Moves[index];
            int from = (uci[1] - '1') * 8 + (uci[0] - 'a');
            int to = (uci[3] - '1') * 8 + (uci[2] - 'a');
            return new EngineMove(from, to, 0);
        }
    }

    // Loads the puzzle list and picks the puzzle of the day.
    public static class ChessPuzzleLibrary
    {
        private const string ResourcePath = "ChessRoyalePuzzles/puzzles";
        private static readonly DateTime Epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static List<ChessPuzzle> puzzles;

        public static int Count
        {
            get
            {
                Load();
                return puzzles.Count;
            }
        }

        // Everyone gets the same puzzle on the same UTC day, with no server involved.
        public static int TodayNumber => Math.Max(0, (int)(DateTime.UtcNow.Date - Epoch).TotalDays);

        public static ChessPuzzle Get(int number)
        {
            Load();
            if (puzzles.Count == 0)
                return null;

            int index = ((number % puzzles.Count) + puzzles.Count) % puzzles.Count;
            return puzzles[index];
        }

        private static void Load()
        {
            if (puzzles != null)
                return;

            puzzles = new List<ChessPuzzle>();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogWarning($"ChessPuzzleLibrary: {ResourcePath} not found in a Resources folder.");
                return;
            }

            foreach (string rawLine in asset.text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;

                // id|fen|moves|rating|themes
                string[] parts = line.Split('|');
                if (parts.Length < 4)
                    continue;

                string[] moves = parts[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (moves.Length < 2 || !int.TryParse(parts[3], out int rating))
                    continue;

                puzzles.Add(new ChessPuzzle
                {
                    Id = parts[0],
                    Fen = parts[1],
                    Moves = moves,
                    Rating = rating,
                    Themes = parts.Length > 4 ? parts[4] : string.Empty,
                });
            }
        }
    }

    // Daily streak: solving today's puzzle on consecutive days grows the streak.
    public static class ChessPuzzleProgress
    {
        private const string LastDayKey = "ChessRoyale.Puzzle.LastSolvedDay";
        private const string StreakKey = "ChessRoyale.Puzzle.Streak";

        public static int Streak
        {
            get
            {
                int last = SafeGet(LastDayKey, -10);
                // A streak ends if yesterday (or today) was not solved.
                return ChessPuzzleLibrary.TodayNumber - last <= 1 ? SafeGet(StreakKey, 0) : 0;
            }
        }

        public static bool SolvedToday => SafeGet(LastDayKey, -10) == ChessPuzzleLibrary.TodayNumber;

        // Returns the new streak length.
        public static int RecordDailySolved()
        {
            int today = ChessPuzzleLibrary.TodayNumber;
            int last = SafeGet(LastDayKey, -10);
            if (last == today)
                return SafeGet(StreakKey, 1);

            int streak = last == today - 1 ? SafeGet(StreakKey, 0) + 1 : 1;
            SafeSet(LastDayKey, today);
            SafeSet(StreakKey, streak);
            return streak;
        }

        private static int SafeGet(string key, int fallback)
        {
            try
            {
                return PlayerPrefs.GetInt(key, fallback);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static void SafeSet(string key, int value)
        {
            try
            {
                PlayerPrefs.SetInt(key, value);
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
                // The streak is a convenience; the game works without saving it.
            }
        }
    }
}
