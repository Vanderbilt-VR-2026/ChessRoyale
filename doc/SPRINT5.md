# Sprint 5

Sprint 5 adds host-configurable multiplayer matches without replacing the existing in-world VR lobby. The host chooses the rules and arena before creating a room, while the guest reviews the synchronized settings and presses **Ready** before play begins.

The other sprint notes are [Sprint 1](SPRINT1.md), [Sprint 2](SPRINT2.md), [Sprint 3](SPRINT3.md), and [Sprint 4](SPRINT4.md). The complete feature design is [Multiplayer Match Configuration and Chess Variants](../docs/designs/multiplayer-chess-variants.md).

## Match configuration

The host can configure:

- **Classic** or **Chaos** game mode;
- for Classic, **Standard** or **Chess960** starting positions, **Three-check** on or off, and **Podium + Mini Table** on or off; and
- the existing **White**, **Black**, or **Random** seat preference.

The configuration is owned by the network authority and cannot be edited after the room is created. The guest sees the same settings as a read-only summary and accepts their exact revision with the **Ready** button. Seat occupancy, readiness, and the active-match phase are tracked separately so a connection change cannot accidentally start or reset a game.

## Chess960

Chess960 uses one of the 960 legal starting positions. Both sides receive the same mirrored back rank, bishops begin on opposite colors, and the king begins between the rooks.

Castling uses Chess960 rules and completes as one authoritative action, including positions where only one piece moves or the king and rook exchange squares. Every rematch keeps the selected match settings but generates a different Chess960 position.

## Three-check

When Three-check is enabled, the network authority counts checks delivered by each player. Delivering a third check wins the game. The replicated counters appear beside the existing match status, and the result screen identifies a Three-check victory.

## Arena options

With **Podium + Mini Table** enabled, both players receive podiums and can independently switch between the miniature table and the full-size board with **Y** (**B** in the Editor).

With it disabled, generated podiums and the mini table are unavailable, and four teleport areas are placed around the board for ground-level play. Players continue to grab pieces directly in VR.

## Chaos

Select **Chaos** when creating a room. Chaos uses the standard starting position and the ground arena. Both players can move at the same time, with one piece held per player and up to three seconds to place it. Teleporting is available between carries. Pieces keep their normal movement patterns, with no castling, en passant, or restrictions for moving into check. Pawns automatically promote to queens.

The first valid drop opens a roughly 100 ms window on the authority. If both players drop onto the same square in that window, both pieces return and cool down for one second. A piece that moves away in the same batch avoids capture. Capturing a king wins, and both kings being captured in one batch draws. Threatened kings are highlighted. The side-mounted **Exit** button returns to the main menu after a second press. Chaos has no chess clock.

Cooldowns after a move are 2 seconds for pawns and kings, 3 for knights and bishops, 4 for rooks, and 6 for queens. Different pieces follow the controller at different speeds. If a player disconnects, held pieces and queued drops are canceled while the seat is reserved for reconnecting.

## Rematches and compatibility

Rematches preserve the host's configuration. Chess960 rematches generate a new position, while Standard rematches reset to the normal layout. A round sequence is included in network actions so a delayed move or promotion request from the previous game is rejected.

This sprint changes the Photon Fusion network state. The Unity Editor and Quest must run builds made from the same revision. Rebuild and reinstall the APK before testing this work with a headset.

## Black-box verification

The project compiled in Unity 6.3 and opened a Photon room in Play Mode. The existing `ABCD` host flow displayed one waiting panel with the room code, synchronized settings, and assigned color. No missing-reference, null-reference, network-spawn, or failed-prefab-instance errors appeared during that flow.

A complete two-player Quest/Editor check is still required for guest Ready, live Chess960 castling, Three-check victory, ground teleporting, and rematch synchronization. For Chaos, also check a disconnect during a carry or queued drop, legal-square hints during opposing moves, both king highlights, and capture feedback when the guest skips a snapshot.
