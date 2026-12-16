# BerryBuryPelago

This mod allows players to play [Berry Bury Berry](https://store.steampowered.com/app/3370870/) as an Archipelago client. For more information on Archipelago visit https://archipelago.gg.

Featuring a built-in text client, players will spend money on the shop to send upgrades to themselves and other players in the multiworld. Other checks can come from milestones, props, cassettes, the golden berry pedestals, black stars and the game's 4 endings.

![Item messages and the chat box in game](https://raw.githubusercontent.com/Videowiz92/BerryBuryPelago-Mod/main/images/example.jpg)

# AI disclosure

This project was picked up and handled by myself (Videowiz92) with full use of Claude Code (Opus 5.5) with the intent on making a polished running version of an Archipelago mod for Berry Bury Berry. I do not have any knowledge of coding with Python or C# so I had Claude write up all the code while I went over what mechanics I wanted and how I wanted them to work. Documentation was created for every process and is saved locally on my computer.

I started the project picking up what work had been done with Caigan's progress, which started with documentation of each prop as well as a Milestone system. The Milestone mechanic has been preserved and built into the final product. New ideas came to mind from previous playthroughs of the base game as well as from a private group of friends who helped do extensive playtesting and design choice. Each mechanic was tested in multiple instances to help Claude understand the game's inner workings as well as what decisions I had in mind.

The mod icon and all included screenshots are my own and no art is AI-generated. All finalized code was reviewed to not contain anything malicious or copyrighted.

Having started this project as a first-time step into making an Archipelago mod, I do plan on maintaining and supporting this project for any further improvements and suggestions.

## What you need

- Berry Bury Berry on Steam
- [r2modman](https://thunderstore.io/package/ebkr/r2modman/) (or another Thunderstore mod manager). BepInEx is installed for you as a dependency.
- [Archipelago](https://github.com/ArchipelagoMW/Archipelago/releases/latest) 0.6.7
- The apworld, `berry_bury_berry.apworld`, from the [BerryBuryPelago releases](https://github.com/Videowiz92/BerryBuryPelago/releases)

## Installing

1. **The mod:** in r2modman, pick Berry Bury Berry, then install BerryBuryPelago. Start the game with **Start modded**.
2. **The apworld:** double-click `berry_bury_berry.apworld`, or copy it into the `custom_worlds` folder of your Archipelago install.
3. **Your options:** in the Archipelago Launcher, click **Generate Template Options** to get a template YAML for Berry Bury Berry. Edit it, then generate the game as usual (see the [Archipelago setup guide](https://archipelago.gg/tutorial/Archipelago/setup/en)).

## Connecting

On the main menu, the connect panel asks for:

- **Server:** address and port, for example `archipelago.gg:38281`
- **Slot:** your player name from your YAML
- **Password:** leave empty if the room has none

Press **Play** once you're connected. Each seed and slot gets its own save, kept apart from your normal saves, so
your vanilla game is never touched. If the connection drops, the day pauses while the mod tries to reconnect; after
10 seconds without the server it returns you to the main menu.

## What is randomized

Every run features checks from **7 Black Star Orbs**, **the game's 4 endings**, **Milestones** and shuffled **Shop Upgrades**.
- **Milestones** - natural checks for different actions
  - **Gnomes** - 5 checks (5/25/50/75/100 consumed)
  - **Props** - 9 checks (5-1,000 consumed)
  - **Coins** - 19 checks (10-50,000,000 banked)
  - **Stars** - 10 checks (10-9,999 banked)
  - **Walls** - 5 checks (1/2/5/10/20 broken)

Additional checks that can be added optionally through the player YAML include:

- **Props** (on by default) - 1,151 checks (first consumption only - normal Star Orbs drop after Rewinding)
- **Berry Buddy Tiers** (on by default) - tier locked behind item, (11 tiers x 7 buddies = 77 checks)
- **Cassettes** - 13 checks
- **Golden Pedestals** - 12 checks
- **Puzzles** (on by default) - the radio code, Picture Memory, the smoothie recipe and the Red String puzzle can be shuffled for each seed
- **Shop** - a complete overhaul of the shop to allow for **two unique play styles**

![Shuffled puzzles](https://raw.githubusercontent.com/Videowiz92/BerryBuryPelago-Mod/main/images/puzzles.jpg)

## Shop Redesign

The shop is overhauled - instead of giving the player their upgrade, purchasing a slot will send a check to the multiworld. Optionally players can add more pages to add more checks to their runs (defaults to 5 pages). **Each page adds 87 checks**.
- **Rewinds** - can be a specified amount to add checks on each Rewind (default 15)
  - **Upgrades** are kept throughout an AP run, unlike vanilla Rewinds resetting a player's upgrades
- **Pages** - a full page of 87 checks (default 5 pages)
  - **Rewind** - unlocks the next page (Rewind 1 > page 2, Rewind 2 > page 3)
  - **Prices** - prices on each page scale depending on how many pages are in the run
    - **1 page** - 100% vanilla prices
    - **5 pages** - (25%, 50%, 75%, 100%, 125%) vanilla prices for each page
    - **Rewind** - scales for each page cost (Rewind 1 > 25%, Rewind 2 > 50%)
- **Full Visibility** - all shop slots are visible from the start
  - **Slot Border** - colored borders are added to slots to depict what type of Archipelago item is in that slot - hovering over the slot will show what check it holds
    - **Aqua** - filler
    - **Blue** - useful
    - **Purple** - progression
    - **Red** - trap
  - **Highlight chain** - slots still need to be purchased in order (Sledgehammer 1 > Sledgehammer 2)
    - A yellow highlight will show which slot needs to be purchased when hovering over a higher slot in the chain
- **Economy Output** - Trap/Filler checks that directly impact your own banked Money will show a `Net` decrease or will adjust the slot's cost to show you how much you would `Gain` by purchasing that slot.

### Shop Play Styles

Two different play styles can be picked in the player YAML which impact certain game mechanics:
- **Classic** - slots cost Money; Buddies are upgraded with the Star Wand for Star Orbs; **Berry Buddy Tier** checks (77 total) can be applied to this mode
- **Star Locked** - every slot must first be unlocked with Star Orbs, then bought with Money to send its check
  - **Orb Cost** - scales from 1-300 Orbs based on scaled Money slot cost (cheapest $1 slot on Shop 1 > priciest $150M slot (scaled) on last page)
  - **Padlock** - Orb locked slots show a padlock instead of a **$** on the star - hovering over the slot reveals the cost to unlock
  - **Berry Buddy Tier** - all Buddies upgrade immediately with a **Progressive Buddy Tier**
    - **Star Wand** is removed from item pool
    - **Tier per Buddy** checks (77 total) cannot be applied to this mode
  - **Minimal Checks** - games that generate with fewer checks (if prop checks are turned off) will receive extra **Coin Milestones** (15/30/60/120/240/480/960/1,920/3,840) to help with early progression

![The shop with Star Locked slots](https://raw.githubusercontent.com/Videowiz92/BerryBuryPelago-Mod/main/images/shop.jpg)

## Goals

- **All props** (default) - consume all props on the map
- **Happiness** - reach the Happiness ending using the **Star Key**
- **Chainsaw** - reach the Chainsaw ending by collecting all 7 Black Star Orbs, listening to all cassettes and putting the gray disk into the PC
- **Gnome** - consume all gnomes on the map, then put the red disk into the PC
- **Belladonna Buddy** - upgrade a Berry Buddy past pumpkin with 9,999 Star Orbs and throw its berry into the hole
- **All 4 Endings**
- **All 4 Endings** + **All props**

A **Rewind X Times** option can be included towards the goal.

## Filler Items

All **Filler** items are weighted and can be adjusted in the player YAML. All weights set to **0** default to **Coin Bundles**. Most Filler will be queued and will wait if it is night or in the shop.

- **Coin Bundle** (weight **30**): Money equal to 10% of your best day. Also pays out in the shop.
- **Star Orb (1)** / **(5)** / **(25)** / **(100)** (weight **12/8/4/1**): a Star Orb of that size pops out of the hole.
- **Berry Shower** (weight **8**): the plant grows berries 3x faster for 10 seconds.
- **Golden Touch** (weight **3**): 30% of the normal berries on the map turn golden.
- **Fuel Refill** (weight **8**): the hole gets back 20% of its fuel tank. Never placed in your own shop. Not rolled when **Infinite Hole Movement** is set to **start_with**.
- **Daylight Bonus** (weight **8**): adds 15 seconds of daylight. Not rolled when **Infinite Day Length** is set to **start_with**.

## Traps

All **Filler** items have a **10% chance** to be a **Trap** item and chance and weights can be adjusted in the player YAML. All traps are weighted equally to **50**. Most Traps will be queued and go off one at a time during the day, never at night or in a cutscene.

- **Growth Slowdown Trap**: berries grow at half speed until the day ends. A second one makes it 0.25x and a third 0.125x. At most 3 go off in a day; the rest wait for the next day.
- **Hole Tax Trap**: the hole takes Money equal to 50% of your best day, never more than you have. Also goes off in the shop.
- **Sundown Trap**: 20 seconds of daylight are lost. Not rolled when **Infinite Day Length** is set to **start_with**.
- **Hole Recall Trap**: the hole snaps back to the middle of the yard.
- **Fuel Leak Trap**: the hole loses a quarter of its full fuel tank. Not rolled when **Infinite Hole Movement** is set to **start_with**.
- **Golden Berry Rot Trap**: 70% of the golden berries on the map turn back into normal berries.
- **Heavy Feet Trap**: you walk slower for 30 seconds.
- **Vacuum Jam Trap**: the vacuum stops working for 30 seconds. Can still use the vacuum's blower.

## Additional Options

- **Hole Growth:** how Progressive Hole Size works
  - **Cap** (default) - hole still grows by feeding it berries, but is capped by how many **Progressive Hole Size** items you have
  - **Direct** - hole instantly grows permanently (Rewind does not reset it)
  - **Vanilla** - No **Progressive Hole Size** items in the pool
- **Rewind Growth** - how you speed up natural berry growth
  - **Progressive Item** - Rewinds will not apply bonus growth. Instead, **Progressive Berry Growth** items are shuffled into the pool - can be specified how many are in the pool by a YAML setting
  - **Vanilla** - Rewinds will apply a +25% increase to berry growth
- **NG+ modifiers:** New Game+ Modifiers can be optionally turned on or shuffled into the item pool
  - **Infinite Day Length** - (off/start_with/item) - item adds a **9th Progressive Day Length** item to the pool
  - **Infinite Hole Movement** - (off/start_with/item) - item adds a **9th Progressive Hole Movement** item to the pool
  - **Fast Ability Cooldowns** - (off/start_with/item) - item adds 4 incremental **Progressive Fast Ability Cooldowns** to the pool
  - **No Walls** - (on/off)
- **DeathLink:** falling into the hole sends a death to everyone linked; a death you receive ends your day like a fall.
- **Buddy Names** - a cosmetic option to add custom names to Berry Buddies

## In game Controls

- **T:** open the chat. Type messages or commands like `!hint <item>`
- **Hold Tab:** list of the upgrades you have received

### Settings

The mod's settings are in `BepInEx/config/BerryAP.cfg`. These options can be toggled freely without needing to restart a run mid-way. Changing these settings will apply the next time you start the game. In r2modman you can edit them under **Config editor**.

- `ItemPopups` / `ChatPopups`: which screen corner the messages appear in
- `HoverCheckText`: show the check text when looking at things (on by default)
- `OpenKey`: the chat key (T by default)
- `SkipEndingCutscenes`: skip the ending cutscenes (on by default)

### Data Management

The mod writes saves in `%USERPROFILE%\AppData\LocalLow\Get(Color) Games\BerryBerry…Berry\ArchipelagoSaves\<seed>_<slot>\` and does not impact existing saves locally or on the cloud. Additional data is tracked under each slot to help the mod determine how many received items have been applied, including filler and traps still waiting, plus your best day's earnings which Coin Bundle and Hole Tax are based on.

To access your vanilla saves, run the game from Steam or **Start Vanilla** in your Mod Launcher.

After completing a multiworld, the folder associated with the finished seed can be deleted safely.

## Bugs and support

Any bugs or recommendations can be posted on the [Issues](https://github.com/Videowiz92/BerryBuryPelago-Mod/issues) page of the Mod Repo.

## Credits

- **Caigan**, who started this project and released it under the MIT license.
- **Videowiz92**: took over the project after Caigan posted they were holding off on further development.
- [Archipelago](https://archipelago.gg) and
  [Archipelago.MultiClient.Net](https://github.com/ArchipelagoMW/Archipelago.MultiClient.Net) (MIT).

This is a fan project, not affiliated with or endorsed by the developers of Berry Bury Berry.

This is an unofficial, community-made project. It is not affiliated with, endorsed by, or supported by the Archipelago project or its developers. Please don't ask for help with it in Archipelago's official channels; report problems on the [Issues page](https://github.com/Videowiz92/BerryBuryPelago-Mod/issues) instead.

## License

MIT. See [LICENSE](https://github.com/Videowiz92/BerryBuryPelago-Mod/blob/main/LICENSE).
