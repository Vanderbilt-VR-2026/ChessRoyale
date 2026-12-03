using System.Collections;
using System.Collections.Generic;
using ChessRoyale.AI;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessRoyale.Puzzle
{
    // Runs the daily puzzle inside the normal chess scene (no scene edits needed).
    //
    // It sets the board to the puzzle position, plays the opponent's scripted moves through the normal rules code,
    // checks each of the player's moves against the solution, and puts the pieces back after a wrong move.
    // Any move that checkmates also counts as solving it, as on Lichess.
    [DisallowMultipleComponent]
    public sealed class ChessPuzzleSession : MonoBehaviour
    {
        private enum State
        {
            Setup,
            PlayerTurn,
            Scripted,
            Wrong,
            Solved,
        }

        private static readonly ChessPieceType[] BackRank =
        {
            ChessPieceType.Rook, ChessPieceType.Knight, ChessPieceType.Bishop, ChessPieceType.Queen,
            ChessPieceType.King, ChessPieceType.Bishop, ChessPieceType.Knight, ChessPieceType.Rook,
        };

        private ChessGameController game;
        private ChessPuzzlePanel panel;
        private ChessPuzzle puzzle;
        private ChessRulesSnapshot lastGood;
        private State state = State.Setup;
        private int puzzleNumber;
        private int moveIndex;
        private int hintsUsed;
        private int mistakes;
        private bool scripted;
        private bool rigPoseSaved;
        private Vector3 rigStartPosition;
        private Quaternion rigStartRotation;
        private readonly List<ChessBoardSquare> hintedSquares = new List<ChessBoardSquare>();

        // AfterSceneLoad only runs once when the app starts (in the main menu, where LaunchPuzzle is still false),
        // so listen to every scene load instead and create the session when the game scene opens for a puzzle.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!MainMenu.LaunchPuzzle || scene.name != "ChessRoyaleVR")
                return;
            if (FindAnyObjectByType<ChessPuzzleSession>() != null)
                return;

            new GameObject("Chess Puzzle Session").AddComponent<ChessPuzzleSession>();
        }

        private IEnumerator Start()
        {
            puzzleNumber = ChessPuzzleLibrary.TodayNumber;
            panel = ChessPuzzlePanel.Create(ShowHint, Restart, NextPuzzle, ReturnToMenu);

            while (ChessGameController.Instance == null || ChessGameController.Instance.RegisteredPieceCount < 32)
                yield return null;

            game = ChessGameController.Instance;
            game.MovePlayed += OnMovePlayed;
            yield return BeginPuzzle();
        }

        private void OnDestroy()
        {
            if (game != null)
                game.MovePlayed -= OnMovePlayed;
            ChessPieceInteractable.SuppressCaptureEffects = false;
            ChessSinglePlayerSettings.GameStarted = false;
            if (panel != null)
                Destroy(panel.gameObject);
        }

        // ---------------------------------------------------------------- flow

        private IEnumerator BeginPuzzle()
        {
            state = State.Setup;
            ClearHint();
            hintsUsed = 0;
            mistakes = 0;
            puzzle = ChessPuzzleLibrary.Get(puzzleNumber);
            panel.ShowNext(false);
            if (puzzle == null)
            {
                panel.SetHeader("DAILY PUZZLE", "No puzzles found");
                panel.SetStatus("The puzzle list is missing from the build.", false);
                yield break;
            }

            bool daily = puzzleNumber == ChessPuzzleLibrary.TodayNumber;
            string color = puzzle.PlayerColor == ChessPieceColor.White ? "White" : "Black";
            panel.SetHeader(daily ? "DAILY PUZZLE" : "PRACTICE PUZZLE",
                $"{color} to move: mate in {puzzle.MateIn}  (rating {puzzle.Rating})");
            panel.SetStatus("Setting up the board...");
            RefreshStreakText();

            ChessSinglePlayerSettings.HumanColor = puzzle.PlayerColor;
            ChessSinglePlayerSettings.GameStarted = true;
            FaceBoardFrom(puzzle.PlayerColor);

            ChessPieceInteractable.SuppressCaptureEffects = true;
            game.ApplyRulesSnapshot(BuildSnapshot(puzzle.Fen), false);
            yield return null;
            yield return null;
            ChessPieceInteractable.SuppressCaptureEffects = false;

            yield return new WaitForSeconds(1.1f); // Let the pieces glide to their squares.

            // The opponent's last move creates the puzzle.
            yield return PlayScripted(puzzle.MoveAt(0));
            moveIndex = 1;
            lastGood = game.ExportRulesSnapshot();
            state = State.PlayerTurn;
            panel.SetStatus("Your move. Find the checkmate.");
        }

        private IEnumerator PlayScripted(EngineMove move)
        {
            scripted = true;
            bool played = game.TryPlayEngineMove(move);
            if (!played)
                Debug.LogWarning($"ChessPuzzle {puzzle.Id}: scripted move {move} was rejected by the rules.");
            yield return new WaitForSeconds(0.9f);
            scripted = false;
        }

        private void OnMovePlayed(EngineMove move)
        {
            if (scripted || state != State.PlayerTurn)
                return;

            ClearHint();
            if (game.Outcome != ChessGameOutcome.InProgress)
            {
                if (IsPlayerCheckmate())
                    Solved();
                else
                    StartCoroutine(WrongMove());
                return;
            }

            EngineMove expected = puzzle.MoveAt(moveIndex);
            if (move.From == expected.From && move.To == expected.To)
                StartCoroutine(ReplyThenContinue());
            else
                StartCoroutine(WrongMove());
        }

        private IEnumerator ReplyThenContinue()
        {
            state = State.Scripted;
            moveIndex++;
            if (moveIndex >= puzzle.Moves.Length)
            {
                Solved();
                yield break;
            }

            panel.SetStatus("Correct! Keep going.", true);
            yield return new WaitForSeconds(0.6f);
            yield return PlayScripted(puzzle.MoveAt(moveIndex));
            moveIndex++;
            lastGood = game.ExportRulesSnapshot();
            state = State.PlayerTurn;
            panel.SetStatus("Your move.");
        }

        private IEnumerator WrongMove()
        {
            state = State.Wrong;
            mistakes++;
            panel.SetStatus("Not quite. Try another move.", false);
            ChessAudio.PlayAt(ChessSfx.Invalid, game.BoardCenter);
            yield return new WaitForSeconds(0.9f);

            // Put every piece back to where it was before the wrong move.
            game.ApplyRulesSnapshot(lastGood, true);
            yield return new WaitForSeconds(0.5f);
            state = State.PlayerTurn;
            panel.SetStatus("Your move.");
        }

        private void Solved()
        {
            state = State.Solved;
            bool daily = puzzleNumber == ChessPuzzleLibrary.TodayNumber;
            if (daily)
                ChessPuzzleProgress.RecordDailySolved();

            string extra = hintsUsed == 0 && mistakes == 0 ? " Perfect!" : string.Empty;
            panel.SetStatus("Checkmate! Puzzle solved." + extra, true);
            RefreshStreakText();
            panel.ShowNext(true);
        }

        private bool IsPlayerCheckmate()
        {
            ChessGameOutcome outcome = game.Outcome;
            return puzzle.PlayerColor == ChessPieceColor.White
                ? outcome == ChessGameOutcome.WhiteCheckmates
                : outcome == ChessGameOutcome.BlackCheckmates;
        }

        private void RefreshStreakText()
        {
            int streak = ChessPuzzleProgress.Streak;
            string today = ChessPuzzleProgress.SolvedToday ? "Today's puzzle: done" : "Today's puzzle: not solved yet";
            panel.SetStreak(streak > 0 ? $"Streak: {streak} day{(streak == 1 ? string.Empty : "s")}   |   {today}" : today);
        }

        // ---------------------------------------------------------------- buttons

        private void ShowHint()
        {
            if (state != State.PlayerTurn || puzzle == null)
                return;

            ClearHint();
            hintsUsed++;
            EngineMove expected = puzzle.MoveAt(moveIndex);
            ChessBoardSquare from = game.FindSquareByIndex(expected.From);
            ChessBoardSquare to = game.FindSquareByIndex(expected.To);
            if (from != null)
            {
                from.SetMoveHint(false);
                hintedSquares.Add(from);
            }

            if (to != null)
            {
                to.SetMoveHint(false);
                hintedSquares.Add(to);
            }

            panel.SetStatus("Hint: move the piece from one marked square to the other.");
            StartCoroutine(ClearHintLater(6f));
        }

        private IEnumerator ClearHintLater(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            ClearHint();
        }

        private void ClearHint()
        {
            foreach (ChessBoardSquare square in hintedSquares)
            {
                if (square != null)
                    square.ClearMoveHint();
            }

            hintedSquares.Clear();
        }

        private void Restart()
        {
            if (game == null)
                return;

            StopAllCoroutines();
            scripted = false;
            StartCoroutine(BeginPuzzle());
        }

        private void NextPuzzle()
        {
            if (game == null)
                return;

            StopAllCoroutines();
            scripted = false;
            puzzleNumber++;
            StartCoroutine(BeginPuzzle());
        }

        private void ReturnToMenu()
        {
            ChessSinglePlayerSettings.GameStarted = false;
            SceneManager.LoadScene("MainMenu");
        }

        // ---------------------------------------------------------------- setting up the position

        // Maps the puzzle's FEN onto the game's 32 pieces. Piece IDs: White back rank 0-7, White pawns 8-15,
        // Black pawns 16-23, Black back rank 24-31. Pieces the puzzle does not use are removed from the board.
        private static ChessRulesSnapshot BuildSnapshot(string fen)
        {
            EnginePosition position = EnginePosition.FromFen(fen);
            ChessPieceSnapshot[] pieces = new ChessPieceSnapshot[32];
            for (int id = 0; id < 32; id++)
            {
                pieces[id] = new ChessPieceSnapshot
                {
                    PieceId = (byte)id,
                    Color = id < 16 ? ChessPieceColor.White : ChessPieceColor.Black,
                    Type = StartType(id),
                    SquareIndex = -1,
                    HasMoved = true,
                    Captured = true,
                };
            }

            for (int square = 0; square < 64; square++)
            {
                int value = position.Board[square];
                if (value == 0)
                    continue;

                ChessPieceColor color = value > 0 ? ChessPieceColor.White : ChessPieceColor.Black;
                ChessPieceType type = (ChessPieceType)(Mathf.Abs(value) - 1);
                int id = TakePiece(pieces, color, type);
                ChessPieceType shownType = type;
                if (id < 0)
                {
                    // A puzzle can have more queens/rooks than the box: a spare pawn stands in, promoted.
                    id = TakePiece(pieces, color, ChessPieceType.Pawn);
                    if (id < 0)
                    {
                        Debug.LogWarning($"ChessPuzzle: no free piece for {color} {type} on square {square}.");
                        continue;
                    }
                }

                int rank = square / 8;
                bool onStartRank = type == ChessPieceType.Pawn && rank == (color == ChessPieceColor.White ? 1 : 6);
                pieces[id].Type = shownType;
                pieces[id].SquareIndex = (sbyte)square;
                pieces[id].Captured = false;
                pieces[id].HasMoved = !onStartRank;
            }

            return new ChessRulesSnapshot
            {
                Pieces = pieces,
                ActiveColor = position.SideToMove > 0 ? ChessPieceColor.White : ChessPieceColor.Black,
                Outcome = ChessGameOutcome.InProgress,
                StatusMessage = string.Empty,
                PendingPromotionPieceId = -1,
                EnPassantSquareIndex = -1,
                EnPassantPawnId = -1,
                HalfmoveClock = 0,
            };
        }

        private static ChessPieceType StartType(int id)
        {
            bool pawn = (id >= 8 && id < 16) || (id >= 16 && id < 24);
            return pawn ? ChessPieceType.Pawn : BackRank[id % 8];
        }

        // Finds an unused piece of this color whose box type matches (pieces with SquareIndex -1 and Captured are free).
        private static int TakePiece(ChessPieceSnapshot[] pieces, ChessPieceColor color, ChessPieceType type)
        {
            for (int id = 0; id < 32; id++)
            {
                if (!pieces[id].Captured || pieces[id].Color != color || StartType(id) != type)
                    continue;
                if (pieces[id].SquareIndex != -1 || pieces[id].Type != StartType(id))
                    continue;

                // Mark as taken right away so the next lookup skips it.
                pieces[id].Captured = false;
                return id;
            }

            return -1;
        }

        // ---------------------------------------------------------------- viewpoint

        // Playing Black means looking at the board from the other side (same approach as the single-player AI).
        private void FaceBoardFrom(ChessPieceColor color)
        {
            XROrigin origin = FindAnyObjectByType<XROrigin>();
            if (origin == null)
                return;

            if (!rigPoseSaved)
            {
                rigStartPosition = origin.transform.position;
                rigStartRotation = origin.transform.rotation;
                rigPoseSaved = true;
            }

            Vector3 position = rigStartPosition;
            Quaternion rotation = rigStartRotation;
            if (color == ChessPieceColor.Black)
            {
                Vector3 center = game.BoardCenter;
                Quaternion turn = Quaternion.AngleAxis(180f, Vector3.up);
                Vector3 offset = rigStartPosition - center;
                offset.y = 0f;
                position = new Vector3(center.x, rigStartPosition.y, center.z) + turn * offset;
                rotation = turn * rigStartRotation;
            }

            CharacterController body = origin.GetComponent<CharacterController>();
            bool bodyWasEnabled = body != null && body.enabled;
            if (bodyWasEnabled)
                body.enabled = false;
            origin.transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
            if (bodyWasEnabled)
                body.enabled = true;
        }
    }
}
