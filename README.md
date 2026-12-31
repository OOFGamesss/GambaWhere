<div align="center"><img src="GambaWhere/Images/Icons/gambawhere.png" alt="Gamba Where Icon" /></div>

# Gamba Where

Find the gamba, join the game, or host your own!

`Gamba Where` is a Dalamud plugin that lets players discover active gamba sessions and host their own with configurable rules, presets, and automatic location updates.

## What It Does

- **Browse live events** in a card-based feed with host name, venue, description, rules, location, and Discord link.
- **See what is coming up** on the Upcoming page, with start times in server time.
- **Filter quickly** by game type and data centre on both lists.
- **Host your own session** for Aviator, Bingo, Blackjack, Chocobo Racing, Lottery, Marbles, Mini Games, Plinko, Poker, Roulette, Scratchcards, Slots, Spin the Wheel, and Web Games.
- **Schedule a session** for later, once or on repeat (weekly, fortnightly, or monthly), with a reminder on your screen when it is due.
- **Save and reuse presets** per game type (add, rename, update, delete, import, export).
- **Build host profiles** with a name, bio, avatar image, and the games you run, then attach them to your hosted events.
- **Recruit and be recruited** through the Recruitment board: venues can advertise for hosts and hosts can advertise for venues.
- **Auto-maintain your listing** with a background location and automatic rules refresh every minute while your session is active.
- **Auto-detect rules** from companion plugins such as Simple Bingo, Simple Roulette, Chocobo Racing, and Mini Games Emporium, with clickable chat prompts where supported.
- **Announce on Discord** via configurable webhooks, including a session snapshot embed and optional banner image.
- **See your session at a glance** with the floating session pill overlay, and edit your manual rules from it while you host.
- **Join games around you**, starting with Spin the Bottle. When somebody hosts one where you are, the Nearby Games window opens and you can join with a button.
- **See and hear the props of those games in the world**, such as the bottle on the floor, turning and stopping for every player at the same time.
- **Spot hosts on your minimap** with colour-coded dice icons for nearby active hosts in your current area, with a hover tooltip showing the host, game, and rules. Each game type has its own colour, and you can toggle the markers and per-game visibility under **Settings -> UI**.
- **Find a host in the Party Finder** straight from an event card. The **Find in PF** button locates the host's live listing and opens it so you can join (available when the event is on your current data centre).
- **Lifestream integration** (optional): one click takes you straight to the gamba. The Lifestream plugin is required for this feature.
- **Game Store**: browse, search, and install plugins that help you run certain games.
- **Alerts**: get an in-game chat line (and optional popup or sound) when a new event matches the data centres, games, venues, or hosts you choose.
- **Booster perks**: Discord server boosters can unlock profile borders and animated card effects with a booster key.
- **Your own colours**: change any colour of the theme under **Settings -> UI**.
- **Guide and Support pages**: step-by-step help inside the plugin, FAQ answers, and a Discord link if you get stuck.

## Commands

- `/gambawhere` - Open the main plugin window.
- `/gw` - Alias for `/gambawhere`.
- `/gambawhereconfig` - Open directly to the settings tab.
- `/gwnearby` - Open the Nearby Games window.

## Interface

The sidebar has six entries, with **Support** at the bottom. **Events**, **Host**, **Recruitment**, **Guide**, and **Settings** open to show the pages inside them.

### Events

#### Live

Discover the games running right now. Refresh the list, sort it, filter it by game type and data centre, and press **Game Info** on a card for the full rules, location, and Discord link. **Teleport** takes you there with Lifestream. The magnifying glass is **Find in PF**: it locates the host's live Party Finder listing and opens it so you can join, available when the event is on your current data centre.

![Live Gamba Events](Images/Screenshots/gambaevents.png)

#### Upcoming

See the sessions hosts have scheduled, with the start time and how long is left. Your own sessions can be started, edited, or cancelled from here.

![Upcoming Gamba Events](Images/Screenshots/upcoming.png)

#### Nearby

The games being played in the place where you are standing. They are run from the host's own plugin, and Gamba Where is how you join them. The same list is in the Nearby Games window, which opens by itself when you arrive somewhere with a game.

![Nearby Games page](Images/Screenshots/nearby.png)

Press **Join**, or type the code from the host first if the game needs one. If joining is closed you can watch, and you are added when the host opens it again.

![Nearby Games window](Images/Screenshots/nearby-window.png)

Each game you join gets its own tab, and you can be in several at once. For Spin the Bottle it shows who is asking, who is answering, the last roll, and the numbered roster. Click a name to target that player.

When it is your turn, a button spins the bottle. It posts `/random` in chat for you.

![Your turn to spin](Images/Screenshots/nearby-your-turn.png)

When you are the one asking, you also get buttons for the host's prompt commands, in case you are stuck for ideas.

![Your turn to ask](Images/Screenshots/nearby-asking.png)

You can hear props too, such as the bottle spinning. The sound comes from the prop, fades as you walk away, and is silent from 15 yalms. Turn it off or change its volume under **Settings -> UI**.

Some props are our own models, such as the OOF Brew bottle, and need the Penumbra plugin. Without it you see one from the game instead, in the same spot and turning at the same time.

**Leave Game** takes you off the host's roster. If you walk away or close the window, you keep your place.

You never have to use this window. Typing the host's join keyword and `/random` in chat works too.

##### What gets sent

- **To look for games**, the plugin downloads a list of scrambled places every 30 seconds and compares it with yours on your own PC. Your scrambled place is only sent when there is a game there.
- **When you join a game**, your scrambled name is sent, so that the host's plugin can recognise you.
- **Names and places are scrambled on your PC first**, so the server never gets a readable one.
- You can turn all of it off under **Settings -> UI**.

#### Alerts

Set up in-game chat alerts for specific **games**, **data centres**, **venues**, or **hosts**.

![Alerts](Images/Screenshots/alerts.png)

Click **+ Add alert**, name it, then choose what it should look for:

- **Games**, **Data Centres**, **Venues**: leave a field on **Any** if you do not want to filter on it.
- **Hosts**: right-click a player in game or in chat and choose **Add to Gamba Where Alerts**.
- Within one field, choosing several values means "match any of these". Across fields, filters combine with AND (for example Chaos under Data Centres and Blackjack under Games both apply).

Each alert needs at least one choice somewhere; an alert with only **Any** everywhere will not fire.

After the first events refresh, matching sessions produce a coloured chat line tagged **GambaWhere** with the game, venue or location, and host. Click that line to open the event in the plugin. The optional popup and sound are under **Settings -> Chat**.

### Host

#### Host Gamba

Set up and run your sessions: choose a profile, venue, and game, fill in the rules or load a preset, add a description, then start now or schedule it for later. You can host up to 5 sessions at once, take a break without closing them, and have them end by themselves.

![Host Gamba](Images/Screenshots/hostgamba.png)

#### Profiles

Create, edit, and delete your host profiles. Each profile carries a name, a bio, a picture, and the games you run, and can be attached to the sessions you host.

![Profiles](Images/Screenshots/profiles.png)

### Recruitment

- **Find a Venue**: hosts browse venues that are looking for a host.
- **Find a Host**: venues browse hosts who are looking for a venue.

Both can be filtered by game type, data centre, and bank, and you can add a post of your own to either.

![Recruitment - Find a Venue](Images/Screenshots/findavenue.png)

![Recruitment - Find a Host](Images/Screenshots/findahost.png)

### Game Store

Browse plugins that pair with hosting. Search by name, filter by category or author, and press **Install** to see how to add one.

![Game Store](Images/Screenshots/gamelist.png)

### Guide

#### Getting Started

A walkthrough of how to host, how to find a host from the plugin or your minimap, how to play a game nearby, how to add a venue, and how to use the recruitment board.

![Getting Started](Images/Screenshots/guide.png)

#### Add Venue

How to add, edit, or remove your venue through the OOF Games Discord, so hosts can pick it from the list. New venues are approved on Discord, almost instantly when an OOF Games mod is available.

![Add Venue](Images/Screenshots/addvenue.png)

#### Gamba Where Bot

Invite the bot to show live games in your own Discord server, with a setup guide and a preview of what it posts.

![Gamba Where Bot](Images/Screenshots/discordbot.png)

### Settings

#### UI

Turn the session pill and the scheduled session reminder on or off and move them, choose how nearby games are shown and how loud their props are, choose which games show a dice on your minimap, and change the colours of the plugin. Each game's dice uses its own colour.

![UI Settings](Images/Screenshots/settings-ui.png)

#### Chat

Choose whether opening a companion plugin reminds you to start a session, and how alerts reach you: popup, sound, and silence while in a duty.

![Chat Settings](Images/Screenshots/settings-chat.png)

#### Discord Webhook

Configure Discord webhooks for your session announcements, with a setup guide and a preview.

![Discord Webhook Settings](Images/Screenshots/discordwebhook.png)

#### Booster Key

Redeem a booster key to unlock profile borders and card effects for Discord server boosters.

![Booster Key Settings](Images/Screenshots/settings-boosterkey.png)

#### Other

See how many pictures are stored on your PC and clear them.

![Other Settings](Images/Screenshots/settings-other.png)

### Support

Read common questions and follow the Discord link for support specific to Gamba Where.

![Support](Images/Screenshots/support.png)

## How to Install Gamba Where

1. Type `/xlsettings` in the in-game chat.
2. Go to the Experimental tab.
3. Paste this link into the **Custom Plugin Repositories** at the bottom:

   `https://puni.sh/api/repository/oof-games`

4. Click the `+` button, ensure it is **Enabled**, and click **Save and Close**.
5. Type `/xlplugins`, search for "Gamba Where", and click **Install**.

## Want to add your venue to Gamba Where?

Join the [OOFGames Discord](https://discord.gg/vM6ff4h5Ym) and we'll get you set up!

## Credits

The minimap host icons use maths and node positions adapted from [MiniMappingway](https://github.com/GemPlugins/MiniMappingway), which is shared under the MIT licence:

```text
MIT License

Copyright (c) 2022 jaycewhite

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
