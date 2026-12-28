# WoW Forever and Classic support

One source branch, one version and one package serve every live version of the game.

| Game | Patch | TOC interface |
|---|---|---|
| Retail | 12.1.7 | `120107` |
| WoW Forever | 1.60.1 | `16001` |
| Mists of Pandaria Classic | 5.5.4 | `50504` |
| Titan Reforged Classic | 3.80.2 | `38002` |
| Burning Crusade Classic Anniversary | 2.5.6 | `20506` |
| Classic Era | 1.15.9 | `11509` |

Only the latest patch of each game is listed. Replace the number when a new patch goes live.

## Behavior

- Every client loads the same posts and images, with the same reader and settings.
- The game filter (All games, Retail, Classic, Forever) starts on the game that is running. It applies to the list, the counters and the login notification.
- A post belongs to the game named in its title or category. Shared articles, such as sales and holidays, also appear for each game named in a section title. WoW Weekly appears for every game. Everything else is Retail.
- Guild sharing uses `C_ChatInfo.SendChatMessage`. When `C_ChatInfo.InChatMessagingLockdown` reports a restriction, the addon explains it instead of sending.
- Every client has the same three themes. They only use textures that ship with the game, and Modern follows the window style of the running client: metal on Retail and Forever, stone on Classic.
- `/bluepostsclient` prints the client, build and interface actually running.
- Each game is a separate installation. Read posts and settings are not shared between them.

## Validation status

| Check | Status |
|---|---|
| APIs, events and templates against the Forever UI source `1.60.1.70338` | PASS |
| Templates and interface functions against the UI sources of the four Classic clients | PASS |
| Load, all posts, filters, commands and settings with six mocked clients | PASS |
| Theme textures and window layouts against the UI sources of the six clients | PASS |
| The three themes with six mocked clients, and an unchanged default look | PASS |
| Window and settings of the three themes on Forever | PASS_IN_GAME |
| Modern and Classic themes on Retail and Classic, and their popups on Forever | PENDING_IN_GAME |
| Retail client | PENDING_IN_GAME |
| Forever client | PENDING_IN_GAME |
| Classic clients | PENDING_IN_GAME |

## In-game checks

- Clean install, `/reload`, relog, full restart, and settings kept.
- The game filter starts on the running game, and a choice is kept after `/reload`.
- `/bp`, Escape, search, category and region filters, class menu, images, maximize button.
- Each theme: title bar, small buttons, selected filter and post, settings, class menu, maximized window, `/bp toasttest`. The choice is kept after `/reload`, and BluePosts looks as before.
- Read and unread state, NEW badge, login notification, `/bp toasttest`.
- Copy link, and guild sharing in and out of combat and instances.
- Minimap button, and the Addon Compartment where the client has one.
- No Lua error.

## Sources

- [Forever UI source](https://github.com/Gethe/wow-ui-source/tree/forever)
- Classic UI sources: [Classic Era](https://github.com/Gethe/wow-ui-source/tree/classic_era), [Anniversary](https://github.com/Gethe/wow-ui-source/tree/classic_anniversary), [Titan Reforged](https://github.com/Gethe/wow-ui-source/tree/classic_titan), [Mists of Pandaria](https://github.com/Gethe/wow-ui-source/tree/classic)
