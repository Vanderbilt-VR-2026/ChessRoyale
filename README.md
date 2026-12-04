Here is the demo video:

https://drive.google.com/file/d/1lno6qiv0EGxBUDgZuXxj2oPQrg8-ZA-R/view?usp=drive_link


## Features Added On and Optimized
 
### 1. Daily Puzzle
 
#### Purpose
 
A full chess game can take 20 minutes or more, which is a long time to wear a headset. The Daily Puzzle is a short session with one goal: find the checkmate. Because the puzzle changes every day, players have a reason to come back, and newer players get practice spotting mates.
 
#### How we built it
 
- **Puzzle data.** `Assets/ChessRoyale/Resources/ChessRoyalePuzzles/puzzles.txt` holds 60 "mate in 1 to 3" puzzles from the [Lichess puzzle database](https://database.lichess.org/#puzzles), which is public domain (CC0). Each line uses the format `id|fen|moves|rating|themes`. We checked every puzzle with a chess library to confirm that each move is legal and the last move is checkmate. We left out puzzles that need castling, en passant, or promotion.
- **Same puzzle for everyone.** The game picks the day's puzzle from the UTC date, so it needs no server and no account.
- **Built on the existing rules.** `ChessPuzzleSession` (`Assets/ChessRoyale/Scripts/Puzzle/`) starts itself when the game scene loads in Daily Puzzle mode and places the puzzle position on the 32 pieces. The opponent's scripted replies go through the normal rules code (`ChessGameController.TryPlayEngineMove`). The player's moves are checked through the controller's `MovePlayed` event. Puzzles therefore follow the same rules as a regular match.
- **Feedback.** After a correct move, the opponent replies on its own. After a wrong move, the pieces go back so the player can try again. Any move that gives checkmate solves the puzzle.
- **Panel.** `ChessPuzzlePanel` has **Hint** (marks the squares of the correct move), **Restart**, **Next Puzzle** (an extra practice puzzle, shown after you solve the daily one), and **Main Menu**. Solving the daily puzzle on consecutive days builds a streak, which is saved on the headset.
 
### 2. Animations
 
#### Purpose
 
On a life-sized board, a captured piece that simply disappears is easy to miss and has no impact. Animations make the important moments easy to read and give the game its "royale" feel. On the homepage, small ambient animations make the palace feel alive before the match starts.
 
#### Designs
 
- **Palace chess set.** `ChessPalaceVisuals` loads one palace model per piece type and uses it for both sides and for promotions. The pieces hold swords.
- **Sword capture.** When a piece captures, `ChessCaptureAttack` walks it to the target, winds up, and swings the sword. The whole sequence lasts about 1.25 seconds. The animation is only visual: the rules have already accepted the move, so the animation never delays or changes the game state, and multiplayer boards stay in sync.
- **Shatter.** `ChessCaptureEffect` keeps a display-only copy of the captured piece until the sword hits it. The copy then breaks into debris that scatters over the board and fades out after about 2.5 seconds.
- **Homepage ambience.** Candle flames flicker (`HomepageFlicker`). The target squares, light shafts, and candle halos glow slowly in and out (`HomepagePulse`); this effect reuses existing materials instead of creating new ones, so it stays light on Quest. The chandelier and banners sway gently (`HomepageSway`). When the player picks a mode, the chosen square flares before the scene changes.
 
### 3. View Change: Desk View + Immersive View
 
#### Purpose
 
Standing on the giant board is the core idea of the game. From floor level, though, players can't see the whole position, and tall pieces hide the ones behind them. The Sprint 4 bird's-eye view tried to solve this by moving the camera above the board. In Sprint 5 we replaced it with two views, and the player can switch between them at any time during a match.
 
#### Designs
 
- **Desk view (default).** The player sits at an interactive miniature chess table (`ChessTablePreview`) that shows the full board within arm's reach. Pieces can be moved directly on the table. The table also shows the legal-move hints and match clocks, and a move on either board updates both.
- **Immersive view.** **Step on Board** teleports the player onto the life-sized board to play among the human-sized pieces. **Back to Table** returns the player to their seat.
- **Switching.** `ChessViewToggle` shows a small button panel that follows the player's head. Players can also press **Y** on the left controller. The toggle only appears during an active match: online, both seats must be filled and no lobby menu can be open. When the match ends, the player goes back to the desk view.
 
### 4. Homepage Change
 
#### Purpose
 
The old start screen was a flat panel with buttons that players pressed with a ray. A chess game should start with chess. Choosing a mode by moving a piece teaches players how to grab pieces before the match begins, and it puts them in the palace setting from the first moment.
 
#### Designs
 
- **Choose a mode by moving a piece.** The menu board tilts toward the player, and each mode has a piece and a glowing target square:
  - Hop the **knight** onto **Single Player**.
  - Advance the **white king** onto **Multiplayer**.
  - Slide the **white queen** onto **Daily Puzzle**.
  - Push the **dark king** over to **Quit**.
- **Forgiving controls.** A piece dropped anywhere except its target square slides back home. A held piece follows the hand but can't leave the board or sink into it. The quit king needs a deliberate push, so an accidental grab can't close the app.
- **Works with any input.** Pieces respond to near grab and to the controller ray. In the Unity editor without a headset, they can be dragged with the mouse (`HomepageMouseDrag`).
- **Same game launch.** `HomepageController` calls the existing `MainMenu` entry points, so starting a game works as before. If Multiplayer can't start (for example, when the headset is offline), the piece returns home and an offline notice appears. The notice disappears when the player picks up a piece again.
