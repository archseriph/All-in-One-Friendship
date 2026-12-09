# All-in-One Friendship

Tired of giving Abigail 400 quartz before she'll even look at you? Sick of Penny hating you just because you forgot to talk to her for 3 days? Yeah me too.

This mod gives you complete control over every single friendship mechanic in Stardew Valley. Make it easier. Make it harder. Make it actually make sense. Everything is configurable, nothing is forced on you.

---

## What it does

Every number the game hides from you is now yours to change:
- How many points you get for talking, gifting, movies, heart events, kisses
- How fast friendship decays when you ignore someone
- Penalties for missed birthdays, bad gifts, hitting people with slingshots
- Passive friendship just from spending time near people
- **Per-NPC multipliers** — make Shane harder to befriend, make Penny a little easier
- Literally everything

And because you shouldn't have to run 5 different mods just to make friendships feel right, this one replaces:

- Friend of a Friend
- Friendship Decay
- Gift Decline
- Witness Bonus
- Passive Friendship

---

## Features

### Friendship Gain

Every point value the game uses for positive interactions is configurable:

- **Talking** — normal greeting, or talking to an NPC while they're busy (separate values). You can also flip the busy-talk into a penalty if bothering people mid-task should have consequences
- **Gifts** — separate values for loved, liked, neutral, disliked, and hated gifts
- **Birthday multiplier** — stacked on top of the gift value (default 8×)
- **Winter Star multiplier** — for Secret Santa gifts (default 5×)
- **Stardrop Tea bonus** — extra multiplier when Stardrop Tea is the birthday or Winter Star gift
- **Movie outing and snack** — fully configurable
- **Spouse morning kiss** — configurable per-kiss point value
- **Heart event choices** — right answer earns a multiplier, wrong answer gets penalized. The actual outcome scales with your choice

---

### Extra Daily Gifts

Vanilla locks you to one gift per NPC per day. This breaks that.

Set **Extra Gifts Per Day** to however many additional gifts you want to allow. Extra gifts don't count against your weekly limit — they're purely bonus interactions.

**Diminishing returns** (optional): the first gift is always full value. Turn this on and each extra gift after that gives a percentage less than the one before it. 20% reduction means the second gift is worth 80%, the third is 64%, and so on. The reduction amount is configurable.

---

### Friendship Loss

Equally configurable on the other side:

- **Daily decay** — points lost per day from not talking. Set to 0 to disable it entirely without touching the decay mode setting
- **Weekly gift requirement** — miss your quota by Sunday and take a penalty. The quota and penalty are both configurable, and the quota can be 0 if you don't want any requirement at all
- **Missed birthday penalty** — for when you genuinely forget
- **Disliked and hated gift penalties** — separate values, defaults match vanilla
- **Slingshot hit penalty** — it's in there. Default is vanilla's 30. Don't hit people with slingshots

---

### Decay Control

Four modes, pick one:

- **Stop at cap** (vanilla default) — decay halts once you hit max hearts
- **Never stops** — decay keeps going even at the friendship cap. If you want to feel the pressure
- **Disabled** — friendship never drops from inactivity
- **Stop at heart level** — set a threshold; any NPC at or above that many hearts just doesn't decay anymore. Everyone else still does

Pet and farm animal friendship can also decay independently if you want them to.

---

### Category Multipliers

Separate gain and loss multipliers for every NPC type. Stack these on top of everything else:

- **Married** — your spouse, gain and loss separately
- **Romanceable at 8+ hearts** — people you're close to pursuing
- **Romanceable below 8 hearts** — early days
- **Non-romanceable at 8+ hearts** — old friends
- **Non-romanceable below 8 hearts** — acquaintances
- **Pet** — your dog or cat, separate from the rest

1.0 is no change. 2.0 doubles everything. 0.5 halves it. They stack with per-NPC multipliers.

---

### Proximity Friendship

Passively gain friendship with NPCs just by being near them — no interaction required. Hang out in Pierre's shop for a while and both of you benefit from the company.

Configure:
- **Radius** — how close is "nearby" (square tile area around you, default 2 tiles)
- **Interval** — how often points are awarded, in 10-minute game ticks (1 tick = 10 in-game minutes)
- **Points per interval** — how much friendship is earned each time the interval fires, before multipliers
- **Require consecutive presence** — when on, an NPC has to be nearby during two scans in a row before earning points. Prevents you from getting credit for someone who just walked past. Recommended to leave this on

Category and per-NPC multipliers apply to proximity gains. The friendship cap is respected — NPCs won't go above their normal max from proximity alone.

---

### Witness Bonus

NPCs are watching. Give Shane a great gift right in front of Marnie and she'll notice. The bonus fires on both talk and gift interactions, and you can control the radius and points.

Enable **exponential stacking** to make it matter even more — each time the same NPC witnesses something, the bonus doubles (1st, 2nd, 4th, 8th time, etc.).

---

### Social Spillover

Befriend Sam and suddenly Jodi and Kent warm up to you a little too. That's how people actually work — your reputation spreads. Three difficulty settings:

- **Easy** — generous flat bonuses, works just from being nice
- **Normal** — bonuses scale with how many hearts you already have with that person
- **Hard** — you actually have to try

Who counts as friends and family is defined in **social_circles.json** (see below).

---

### Family Gift Bonus

Simpler alternative to social spillover — only family members benefit, and only from gifts, not talk. Gift Haley something nice and Emily hears about it overnight. Ignored when social spillover is already enabled.

You can also enable **family spillover losses** — family members take a hit when you miss someone's birthday or go a whole week without talking to them.

---

### Festival Bonus

All NPCs at a festival gain a small friendship bump the morning after. Configurable point value, off by default.

---

### Gift Fatigue

No more giving Lewis the same hot pepper every single day for 3 years. NPCs get a bit bored of the same thing over time — the gift still works, just not quite as well.

- Loved gifts can drift down to liked, then neutral after too many repeats
- Resets on a timer (default: one in-game year)
- The number of repeats before fatigue kicks in is configurable
- In multiplayer, drift can be shared across all players or tracked individually

---

### Per-NPC Settings

Every NPC that can gain hearts gets their own:

- **Gain multiplier** (0.5× to 1.5×) — scale how fast friendship builds with that specific person. Stacks with category multipliers
- **Starting hearts** (0–2) — give a new save a small head start with certain NPCs. Has no effect on existing saves

---

### Cheats & Limits

- **Spouse max hearts** — raise the cap up to 20 hearts for married NPCs (vanilla is 14)
- **Blue Jazz cheat item** — give an NPC a Blue Jazz flower for an instant, configurable friendship boost. Off by default

---

### Multiple Spouses

If you're using a multiple spouses mod, toggle this on so all your married NPCs use the Married category multipliers instead of only the first spouse. You can also enable **count every spouse kiss** so each spouse's morning kiss grants points, not just the first one.

---

### Debug Logging

Three levels:

- **None** — silent (default)
- **Daily** — logs overnight events: decay corrections, penalties, spillover bonuses, festival bonuses
- **Immediate** — logs everything in real time as it happens: talk, gift, kiss, proximity, heart events

Useful for confirming your settings are working the way you expect.

---

## social_circles.json

This file ships with the mod and is where **all NPC relationships live**. It defines who counts as family and who counts as a social connection for the witness bonus, social spillover, and family gift bonus systems.

Vanilla NPCs are all pre-mapped. Extended relationships for **Stardew Valley Expanded**, **Ridgeside Village**, **Sunberry Village**, **East Scarp**, and several standalone NPC mods are included out of the box.

Want to add a custom NPC from another mod? Add them here. Want to change who benefits when you befriend Penny? Change it here. No coding, no recompilation — just open the file and edit.

It lives right in the mod folder next to the DLL.

---

## Install

1. Install SMAPI
2. Drop the mod folder into your Mods directory
3. Launch the game
4. Open GMCM and adjust to taste

No GMCM? It works fine — defaults are tuned to be reasonable. You can also edit `config.json` directly.

---

## Compatibility

Works with:
- **Generic Mod Config Menu** — optional but highly recommended
- **Negative Hearts** — plays well together, friendship is allowed below zero when that mod is detected
- **Any multiple spouses mod** — just toggle "Using a multiple spouses mod" in the settings
- **All custom NPCs** — they'll automatically show up in per-NPC settings and proximity/witness tracking
- **Pretty much everything else**

This mod doesn't fight vanilla. It lets vanilla run, then quietly adjusts the numbers afterwards. That's why it gets along with almost everything.

---

Have fun.

And stop hitting people with slingshots.
