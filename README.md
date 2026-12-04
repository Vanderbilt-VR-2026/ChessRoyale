Here are the demo videos:

https://drive.google.com/file/d/1Z7i7TYAXU6NCSvZC5HGetwxbaavaemxO/view?usp=drive_link
https://drive.google.com/file/d/1o4M4E3LTBNJWkatZP0fR8uSeg0Yhp6nL/view?usp=drive_link

# Chess Royale

Chess Royale is a Meta Quest 3 chess game set in a palace hall. Play the computer, join a friend online, or solve a daily checkmate puzzle. During a match, you can move life-sized pieces on the hall floor or play from an interactive miniature table.

It is built in Unity **6000.3.23f1** with OpenXR, the XR Interaction Toolkit, and Photon Fusion, for Meta Quest 3.

See [Sprint writeups](doc/SPRINTS.md) for earlier milestones.

## Sprint 5 highlights

- **Palace homepage.** Choose a mode by moving a chess piece on the menu board. Hop the knight onto **Single Player**, advance the white king onto **Multiplayer**, or slide the white queen onto **Daily Puzzle**. Tip the dark king to quit. [PR #116](https://github.com/Vanderbilt-VR-2026/ChessRoyale/pull/116)
- **Interactive miniature chess table.** See the full board from your seat and move pieces directly on the table. Legal moves made on either board update both views, and the table mirrors legal-move hints and match clocks. [PR #109](https://github.com/Vanderbilt-VR-2026/ChessRoyale/pull/109)
- **Palace pieces and capture animations.** The palace chess set includes sword-equipped pieces that animate when they capture. [PR #114](https://github.com/Vanderbilt-VR-2026/ChessRoyale/pull/114)
- **Daily Puzzle.** Solve a new mate-in-one to mate-in-three puzzle each day, with hints, retries, and a streak saved on the headset. [PR #113](https://github.com/Vanderbilt-VR-2026/ChessRoyale/pull/113)

The homepage, miniature table, and capture effects came together in [PR #117](https://github.com/Vanderbilt-VR-2026/ChessRoyale/pull/117), with the full integration in [PR #120](https://github.com/Vanderbilt-VR-2026/ChessRoyale/pull/120).

## Getting started

### In the editor

Open `Assets/ChessRoyale/Scenes/MainMenu.unity` and press **Play**. The palace homepage is the first scene in the build. See the [setup guide](doc/SETUP.md) for Asset Store imports and Quest build instructions.

### On a Quest

To run Sprint 5 on Quest, build and install the current project using **File > Build Profiles > Android > Build and Run**. The [Sprint 3 APK](chessRoyale.apk) is the October 29 build.

## How a match goes

**Single player.** Move the knight onto **Single Player**, then choose your color and difficulty. You can replay after the result or use **Exit** to return to the palace homepage. Single player runs locally.

**Multiplayer.** Main menu, Multiplayer, then Join or Create. Leave on that screen returns to the main menu. Create shows a four-letter code, and Lobby returns to Join or Create, including while the room is still connecting. Join uses an A–Z keyboard on the panel. A missing room stays on the join screen. The clock appears when both players are in. Lobby on the clock leaves the match. At the end the panel says You Win, You Lose, or Draw, then Rematch or Return to Lobby. Rematch starts only after both players agree.

## What is true today

- A nearby grip and a far ray can both move a piece.
- The clock stays hidden until both players are in the room.
- Rematch waits until both players agree.
- Single player does not open a Photon session.
- If a headset drops mid-game, it tries to rejoin for 25 seconds. The other player holds that seat for 30 seconds.

## The game

The game includes:

- A clean board made from 64 independent `ChessBoardSquare` objects.
- Human-sized palace chess pieces and an interactive miniature board.
- Near grabbing with the controller grip and distance dragging with the controller ray.
- Upright piece handling, board-elevation recovery, and automatic square-center snapping.
- Turn enforcement, legal-move validation, captures, and king-safety checks.
- Boundary-glow hints around valid destination squares.
- Check, checkmate, stalemate, repetition, fifty-move, and insufficient-material draws.
- Castling, en passant, and in-world pawn-promotion selection.
- Photon Fusion shared-mode multiplayer for two players, with four-letter rooms, White and Black seats, synced moves, a shared chess clock, and a rematch that starts only after both players agree.

The project includes the VR main menu and `Assets/ChessRoyale/Scenes/ChessRoyaleVR.unity`, with board teleportation and networked play. Background music and sound effects are included (see [Audio](#audio)).

## Palace homepage

<img width="1672" height="941" alt="Palace homepage with chess pieces for selecting a game mode" src="https://github.com/user-attachments/assets/8fd9585d-ddc3-4d79-b748-6e8fcb118edf" />


## Single player: playing the computer

Choosing **Single Player** opens a setup panel in front of you:

- **Play as:** White, Black, or Random. Playing Black turns you to face the board from Black's side, and the computer moves first.
- **Difficulty:**

| Level | How it plays |
|---|---|
| **Easy** | Looks one move ahead without checking replies, picks among "good enough" moves, and sometimes plays a random one. Grabs free pieces, walks into recaptures. |
| **Medium** | Looks three moves ahead and plays out captures to the end. Spots forks and punishes blunders. |
| **Expert** | Keeps looking deeper (iterative deepening) for about two seconds per move, typically 5 to 8 moves ahead. Plays solid, tactical chess. |

The panel returns after each game with the result, so you can rematch or change level. The setup is remembered between sessions.

**How it works.** `ChessEngine` (`Assets/ChessRoyale/Scripts/AI/`) is a classic alpha-beta chess engine in plain C#: it generates moves, searches ahead while pruning lines that can't beat the best found so far, settles captures before judging a position (quiescence search), and scores positions by material plus piece placement (piece-square tables). `ChessAIPlayer` gives it a copy of the board and runs it on a background thread, so the headset never stutters while it thinks, then plays its move through the same rules code as a human move. The search allocates no memory per position, which avoids garbage-collector pauses on Quest.

**Tested outside Unity.** The move generator matches the published *perft* counts (every legal move sequence to a fixed depth) for six standard test positions, about 6.9 million positions in total, covering castling, en passant and promotion. Search tests confirm it finds checkmates, wins free material, avoids a poisoned pawn, and promotes. In engine-vs-engine games, Medium beat Easy 10-0, and Expert beat Medium 3-0 with 1 draw.

Claude was used to help write the chess engine, the AI player and setup panel, and their tests; the team reviewed and play-tested it on Meta Quest 3.

## Daily puzzle

Slide the **white queen** onto the glowing **Daily Puzzle** square in the palace home menu. It sets the board to a "mate in 1 to 3" puzzle; you play the side to move and find the checkmate.

- **Same puzzle for everyone each day.** The puzzle is picked from the built-in list by UTC date, so no server or account is needed.
- **Feedback.** A correct move makes the opponent reply automatically. A wrong move puts the pieces back so you can try again. Any move that gives checkmate counts as solving it.
- **Buttons.** **Hint** marks the squares of the right move, **Restart** resets the puzzle, **Next Puzzle** (after solving) goes on to an extra practice puzzle, **Main Menu** leaves.
- **Streak.** Solving the daily puzzle on consecutive days grows a streak, saved on the device.

**How it works.** `ChessPuzzleSession` (`Assets/ChessRoyale/Scripts/Puzzle/`) creates itself when the game scene loads in Daily Puzzle mode. It maps the puzzle's position onto the 32 pieces, plays the opponent's scripted moves through the normal rules code (`ChessGameController.TryPlayEngineMove`) and checks your moves through the controller's `MovePlayed` event.

**Puzzle data.** `Assets/ChessRoyale/Resources/ChessRoyalePuzzles/puzzles.txt` holds 60 puzzles taken from the [Lichess puzzle database](https://database.lichess.org/#puzzles), which is released under CC0 (public domain). Each was checked with a chess library: every move is legal and the last one is checkmate. Puzzles that need castling, en passant or promotion were left out. To add more, append lines in the same `id|fen|moves|rating|themes` format.

## Bird's-eye view (Sprint 4, in progress)

In VR, the default player view looks at the board from one side at an angle. Pieces on the far side are smaller and harder to read, and tall pieces can block the ones behind them. The bird's-eye view moves the camera directly above the board so players can **see the whole board and the overall position at once**, which makes it easier to plan moves and spot threats. Tracked in [#69](https://github.com/Vanderbilt-VR-2026/ChessRoyale/issues/69).

**Player view (default).** The normal seated view of the board. A toggle bar at the bottom shows which view is active, with a hint to press **Y** on the left controller to switch.

<img width="1280" height="720" alt="ad38e130d669255d18a67437158c471d" src="https://github.com/user-attachments/assets/5a9a5189-8558-485e-b539-1e4e2d4d6a49" />


**Bird's-eye view.** The camera sits directly above the board. All 64 squares and every piece are visible, with file (a–h) and rank (1–8) labels around the edge. Players can still pick up and move pieces in this view. Pressing **Y** again returns to the player view.

<img width="1280" height="720" alt="0da2c4c0153307667b80fb8cdbfcacfa" src="https://github.com/user-attachments/assets/67d42cde-30c4-4c8f-b1a8-ff5808435545" />


**Planned behaviour:**

- Toggle between the two views with **Y** on the left controller or the on-screen toggle.
- The camera moves smoothly between views instead of cutting.
- Grabbing, dragging and placing pieces work the same in both views.

Development happens on the `feature/birds-eye-view` branch and is merged into `sprint-4` through a pull request after review and headset testing.

## VR controls

| Action | Input |
|---|---|
| Grab a nearby piece | Hold **Grip** near the piece |
| Drag a piece from a distance | Point the controller ray and hold **Trigger** |
| Place a piece | Release over a valid square |
| View possible moves | Select or grab a piece to show glowing square boundaries |
| Choose a promotion piece | Point at the in-world promotion option and select it |
| Reset the board | Select the reset control in the scene |

Invalid moves are rejected and return the piece to its previous square. Captured pieces are removed without physically knocking other pieces over.

## Audio

`ChessAudio` (`Assets/ChessRoyale/Scripts/ChessAudio.cs`) plays the background music and sound effects. It creates itself when the game starts and stays alive across the menu and match scenes, so no scene setup is needed.

Sounds are loaded by file name from `Assets/ChessRoyale/Resources/ChessRoyaleAudio/`. To add or replace a sound, drop an `.mp3`, `.wav`, or `.ogg` with the matching name into that folder. Any file that is missing is skipped, and the Console lists which ones on Play.

| File name | Plays when |
|---|---|
| `music_game` | Looping background music (menu and match) |
| `music_menu` | Optional: separate menu music; falls back to `music_game` |
| `sfx_grab` | A piece is picked up (3D, from the piece) |
| `sfx_move` | A move completes, yours or your opponent's |
| `sfx_capture` | A move captures a piece |
| `sfx_check` | The side to move is in check |
| `sfx_invalid` | An illegal move snaps the piece back (3D, from the piece) |
| `sfx_promotion` | A pawn promotion is chosen |
| `sfx_victory` | You win (single player: any checkmate or win on time) |
| `sfx_defeat` | You lose (online) |
| `sfx_draw` | Stalemate or another draw |
| `sfx_new_game` | The board resets or a rematch starts |
| `sfx_opponent_joined` | The second player joins your online room |
| `sfx_ui_click` | Any menu, keyboard, or lobby button is pressed |

Game sounds come from watching `ChessGameController` state (turn, captures, check, result) instead of hooking `TryMove`, so an opponent's move that arrives over Photon sounds the same as a local one. Volumes for music, effects, and UI are on the `ChessAudio` object in Play Mode.

## Multiplayer (Photon Fusion)

Online play follows the structure of the class tutorial project (*Photon Fusion With Unity XR Interaction Toolkit*): Fusion **Shared mode**, a Fusion Network Manager, NetworkEvents, a master-client-owned shared object, NetworkTransform avatars that follow each player's own XR rig, and Photon Voice.

| Tutorial piece | Chess Royale version |
|---|---|
| **Fusion Network Manager** object with a `NetworkRunner` and `NetworkEvents` | `Fusion Network Manager` in `ChessRoyaleVR` (`ChessFusionRoomManager`). Each Create/Join starts a fresh copy of `FusionNetworkRunner.prefab` (runner + NetworkEvents + scene manager + voice). Runners are single-use, so a fresh one per attempt is what makes Leave → Create and reconnecting work. |
| Session name selects the room | A random four-letter room code is the session name. Join opens a letter keyboard. |
| **Lobby controller** spawned by the master with `SharedModeStateAuthMasterClient` and *Is Master Client Object* on, *Destroy When State Authority Leaves* off | `ChessNetworkGameState.prefab` (seats, board snapshot, chess clock, rematch votes). Same flags, so if the room creator leaves, the other player takes over the room instead of losing it. |
| **Network Player** avatar: head and hands with `NetworkTransform`, copied from the local XR rig; the owner hides its own copy | `ChessNetworkPlayer.prefab` (`ChessFusionPlayer`): head, gloved hands, and a body tinted to the player's color. Each headset keeps its own scene XR rig; it is moved to the White or Black side when the match starts. |
| **Photon Voice**: `FusionVoiceClient` + `Recorder` following the Fusion room, speaker prefab for incoming voices | Same, on the runner prefab. The microphone only records after permission and once both connections are up. Voice is off when **App Id Voice** is empty. |
| **Reconnect** on connection failure | If your headset drops mid-game, it automatically rejoins the same room code for up to 25 seconds. The other player's side holds your seat for 30 seconds (shown on the clock) before awarding the win. |

Chess moves are not physics objects: a player's move is sent to the room's authority as a request, checked against the full rules, and the resulting board is published to both players. A request that gets no answer within 4 seconds returns the piece, so the board never locks up.

### One-time multiplayer setup

1. `Assets/Photon/Fusion/Resources/PhotonAppSettings.asset` already has the team's **App Id Fusion**, **Fixed Region** `us`, and **App Version** `chessroyale-1`. Every headset must use builds with the same three values.
2. Optional voice chat: in the [Photon Dashboard](https://dashboard.photonengine.com/), create a **Voice** application and paste its ID into **App Id Voice** in the same asset.
3. Let Unity finish importing the Photon Voice package (it is listed in `Packages/manifest.json` and needs Git installed).
4. Run **Tools > Chess Royale > Configure Photon Fusion** once. It builds the avatar, game-state, runner, and voice-speaker prefabs, wires them to the Fusion Network Manager in `ChessRoyaleVR`, and rebuilds Fusion's prefab table. Commit the resulting prefab and scene changes.
5. Build to every headset. One player taps **Multiplayer > Create** and reads out the code; the other taps **Join** and enters it.

### Testing checklist (two headsets)

| Try | Expect |
|---|---|
| Create on headset A, join on headset B | Both enter the match. A is White, B is Black, and each sees the other's head, hands, and body. |
| Make moves on both sides | Both boards and clocks stay in sync. Illegal or out-of-turn moves snap back. |
| Talk (with a Voice App ID) | Each player hears the other. |
| Mid-game, turn off Wi-Fi on B for about 10 seconds, then back on | A's clock shows the 30-second countdown. B shows "Rejoining room…", then the match resumes with the same board. |
| Mid-game, close the app on A (the room creator) | B keeps the room. After 30 seconds B wins by disconnect. |
| Leave and Create again without restarting the app | A new room works. |

## Setup and Quest build

See [doc/SETUP.md](doc/SETUP.md) for environment, Asset Store import, and Meta Quest build instructions. Sprint 5 uses the checked-in scenes in `Assets/ChessRoyale/Scenes/`.

Quick start:

1. Install Git LFS and clone the repository.
2. Open the project with Unity **6000.3.23f1** and Android Build Support.
3. Import the required Asset Store packages through **Window > Package Management > My Assets**.
4. For online matches, choose **Tools > Chess Royale > Configure Photon Fusion** (see [Multiplayer](#multiplayer-photon-fusion)).
5. Open `Assets/ChessRoyale/Scenes/MainMenu.unity` and test it in Play Mode.
6. Use **File > Build Profiles > Android > Build and Run** to install it on a developer-enabled Meta Quest.

The separately licensed Asset Store source folders and generated Unity/build directories are intentionally excluded from Git.

## Team

| Team member | Major | Role | Owns |
|---|---|---|---|
| RuoHan Chen | CS | GitHub Manager | Chess rules, piece placement, Photon rooms, and match sync |
| Derrick Seo | CS | Communications Director | Music and sound effects |
| Sarina Liu | CS | Design Director | Hall, lighting, timer, and the Sprint 3 design notes |
| Feiyuan Yang | CS | Asset Manager | Teleportation, the VR main menu, and sprint documentation |

## Product sense

These features are in the game because they make Chess Royale a better fit for VR.

### Features that make sense for this game

| Feature | Why it earns its place |
|---|---|
| Standing on a giant board with human-sized pieces | This is the core idea. It is something only VR can offer; a normal-sized board on a table would just be a worse version of 2D chess. |
| Glowing move hints on squares | Pieces are big and the board is wide, so it is hard to see legal moves from the ground. The glow replaces looking down at a small board and makes the game approachable for people who don't know chess well. |
| Starting inside the hall instead of a flat menu | The first thing the player sees sets the mood. It also means no separate 2D menu to design and maintain. |
| Gloved hands that change between menu and match | Showing a pointer ray only when it is useful keeps the match uncluttered and makes grabbing feel physical. |
| In-world promotion picker | A floating 2D dialog would break immersion; choosing the piece in the world keeps the player in the space. |
| Four-letter room codes with an in-headset letter keyboard | Typing is hard in VR. A short, letters-only code is something a person can read across a room and tap in quickly. |
| Rematch only when both players agree | Prevents one player from resetting the board on the other. |
| Spatial sound for piece grabs and illegal moves | On a board this big, sound coming from the piece helps the player notice what happened and where, without reading text. |

## AI usage

OpenAI ChatGPT and Codex were used under human direction to help:

- organize product requirements and the GitHub Kanban board;
- prototype and refine Unity C# gameplay code;
- investigate editor, build, and VR interaction issues;
- prepare documentation and organize the stacked pull requests.

AI-generated suggestions are reviewed through the pull-request workflow and should be black-box tested in Unity and on Meta Quest before merge. AI is used as a development aid; it is not an in-game feature and does not make chess moves for the player.

Claude was also used as a step-by-step guide for configuring the XR Interaction Toolkit (world-space menu UI, controller ray interaction, teleportation areas and layers), explaining Git branching and merge-conflict resolution, troubleshooting Quest USB debugging, and drafting PR and README text. Start and end screen layouts were designed by the team, and AI helped write their code. All changes were configured, tested on Meta Quest 3, and debugged by the team.

Claude was used to help restructure the Photon Fusion networking to follow the class tutorial (network manager and runner prefab, master-client game state, avatars, voice, reconnect) and to review it for bugs; the team configured, built, and tested it on Meta Quest headsets.

Claude was used to help write the `ChessAudio` sound system and to draft the product-sense section above; the audio was chosen, placed, and tested by the team, and the product-sense recommendations were reviewed and edited by the team.

