# BluePosts - Blizzard Blue Posts Reader for WoW

**BluePosts** is a lightweight World of Warcraft addon for Retail, Classic and WoW Forever that lets you read bundled Blizzard blue posts directly in game.

Stay informed about **class changes, hotfixes, announcements and community updates** without alt-tabbing. BluePosts includes a clean in-game reader with search, category filters, unread tracking, login notifications, Addon Compartment and minimap support, and quick links to the original Blizzard forum posts.

[![CurseForge](https://img.shields.io/badge/CurseForge-BluePosts-orange?logo=curseforge)](https://www.curseforge.com/wow/addons/blueposts)
[![WoW Retail, Classic and Forever](https://img.shields.io/badge/WoW-Retail%20%7C%20Classic%20%7C%20Forever-blue)](https://worldofwarcraft.blizzard.com/)
[![Game Version](https://img.shields.io/badge/Midnight-12.1.7-blueviolet)](https://worldofwarcraft.blizzard.com/)
[![Language](https://img.shields.io/badge/Lua-90%25-2C2D72)](https://www.lua.org/)
[![License](https://img.shields.io/badge/License-Apache--2.0-green)](https://www.apache.org/licenses/LICENSE-2.0)

## Why BluePosts?

Blizzard blue posts often contain important information about WoW updates, class tuning, hotfixes and upcoming changes. BluePosts brings those packaged official posts into your World of Warcraft UI so you can browse them from inside the game client.

BluePosts does not fetch live forum data while you play. Posts are bundled with each addon release for a fast, lightweight and reliable in-game archive. With CurseForge automatic updates enabled, new BluePosts releases can be installed automatically when they become available.

## Features

- Browse bundled Blizzard blue posts in a dedicated in-game reader.
- Search posts by title/category and search inside the selected post body.
- Filter posts by game (Retail, Classic, Forever), region and category. The game filter starts on the version you are playing.
- Track read and unread posts across all your characters.
- See a NEW badge for 3 days on the posts you just received, even after skipping a few addon updates.
- Read Blizzard's answer first when it was posted in a player's topic.
- Toggle an unread-only view from the header.
- Open posts from the Addon Compartment, a minimap button, or a LibDataBroker launcher.
- Open an in-window settings panel from the title bar.
- Choose a theme: BluePosts (default), Modern (the window style of your game) or Classic (the dialog boxes of the original game). It changes at once, without a reload.
- Show a login toast for the latest new unread blue post.
- Configure notifications, toast duration and position, date format, reader text size, minimap button visibility, auto-read behavior, and guild share confirmation.
- Copy the original forum link for the selected post.
- Share the selected post to guild chat.
- Jump directly to class sections inside class hotfix posts.

## Requirements

One of these versions of the game:

- Retail: Midnight 12.1.7
- WoW Forever 1.60.1
- Classic: Mists of Pandaria 5.5.4, Titan Reforged 3.80.2, Burning Crusade Anniversary 2.5.6, or Classic Era 1.15.9

## Installation

1. Extract the `BluePosts` folder into the `Interface\AddOns` folder of your version of the game, for example `World of Warcraft\_retail_\Interface\AddOns`.
2. Launch the game and enable `BluePosts` on the character selection screen.

No external dependencies are required for the release package. The required libraries are bundled with the addon.

## Usage

- `/blueposts` opens or closes the main window. Escape closes it too.
- `/bp` is the short command alias.
- `/bp reset` resets the window position and size.
- `/bp minimap` toggles the standalone minimap button.
- `/bp toasts` toggles login notifications for new unread posts.
- `/bp toasttest` previews the current toast without consuming the saved login notification state.
- `/bp theme` shows the current theme, and `/bp theme modern`, `/bp theme classic` or `/bp theme blueposts` changes it.
- `/bp settings` or `/bp options` opens the settings panel.

## Included Files

The release archive contains only addon runtime files:

- Lua source files
- TOC metadata
- Bundled libraries
- Bundled post media
- Release documentation

Build scripts and local tooling are not part of the packaged addon.

## Notes

- Post content is packaged with the addon release. New Blizzard posts require a newer addon package.
- Posts stay in the addon for about 30 days after Blizzard published them.
- Articles that cover several versions of the game, such as WoW Weekly or a sale with a Classic section, appear under each of them.
- Read state, filters, theme, date format, minimap button visibility, window placement, reader preferences, and toast preferences are saved in `BluePostsDB` account-wide.
