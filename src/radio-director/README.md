# Radio Director

People talk on the radio while you fly, and react to what happens. This plugin gives a mission a story: a briefing, characters
on both sides, warnings, and an ending that fits how it went. Twenty-one of the pack's missions have one, in the `story.json` of
their [folders](../../missions/README.md).

- The mission's own messages are spoken instead of shown in the message box. Warnings that must be read stay there as well.
- Lines take turns. Only a warning cuts in, and a line that comes too late to make sense is dropped.
- With NOWT, the words show with the other radio captions, the stories wait while an ace talks, and Overwatch and the WSO
  wait for the stories. Without NOWT, the words go to the message box.
- In multiplayer everyone hears the story on their own computer. Players without the plugin read the mission's messages.

The recordings aren't in this repository. A line without one is shown as text for as long as it takes to read. A pack for every mission is
left out when it has no recordings at all.

While you only watch, you hear the side of the unit you follow. In every other mission, people around you [react to the battle](General/README.md).

## Settings

In `BepInEx/config/tanged123.radiodirector.cfg`, from the next mission on:

| Setting | Meaning |
| --- | --- |
| Enabled | Turns all of it off |
| Reactions In Every Mission | How much the people around you say in any mission: Off, Low or Normal |
| Volume | From 0 to 1 |

## Packs

A pack is a folder in `plugins/RadioDirector/packs` with a `script.json` and its recordings. The `story.json` of a mission is
such a script.

```json
{
  "mission": "Modpack Superweapon",
  "cast": {"maren": {"name": "Dr. Maren"}, "roth": {"name": "Colonel Roth", "enemy": true}},
  "lines": {
    "bunker-1": {"by": "maren", "say": "That was the fire control."},
    "bunker-2": {"by": "roth", "say": "Then we aim by hand."}
  },
  "triggers": [
    {"on": "destroyed", "when": {"unit": "Battery 2"}, "if": ["!gun"], "priority": "story", "play": [["bunker-1", "bunker-2"]]}
  ]
}
```

Without `mission` the pack works in every mission. A line's recording is `<line>.ogg`. A speaker that many units share has
`voices`, a list of names: a unit keeps the voice it is given, and the recordings are `<line>@<voice>.ogg`.
A line can have `voices` too, if only some of them say it. With `own`, units that already have another voice on the radio don't take
the role. `{enemy}` in a speaker's name is the other side's. `speak` and `feel`
of a line are only for the recording: the words as they are pronounced, and the mood.

### Events

| `on` | When | Known about it |
| --- | --- | --- |
| `mission started` | | |
| `message` | The mission shows a message | `text` |
| `objective started`, `objective done` | | `text`, the objective's name |
| `destroyed` | Any unit is lost | the unit, and `by`: `you`, `own` or `enemy` |
| `airborne` | You take off, or start in the air | your aircraft |
| `hit` | Your aircraft is damaged, once a second at most | your aircraft |
| `fuel low` | Below 15 percent, once per aircraft | your aircraft |
| `lost aircraft` | You lose the aircraft you were flying | |
| `won`, `lost` | The mission ends | |

`when` can ask for `text`, `unit` (its name in the mission), `type` (its key), `kind` (`aircraft`, `ship`, `building`,
`missile`, `vehicle`), `side` (`own`, `enemy`) and `by`. Names may end in `*`, and several are separated by `|`. `within` is the
largest distance in metres.

### Triggers

| Key | Meaning |
| --- | --- |
| `play` | Exchanges to choose from, each a list of lines spoken in a row. None comes back before all the others were heard, also across missions and sessions |
| `if` | Flags that must be up, or with `!` must not be, both when the event comes and when the first line starts |
| `set` | Flags to put up, or with `!` to take down |
| `priority` | `chatter` (only when it is quiet), `normal`, `story`, `urgent` (cuts in) |
| `nth`, `once`, `chance` | Only the nth matching event, only the first, or only with this chance |
| `after` | Seconds to wait first |
| `stale` | Seconds it may wait for its turn. By default 3, 8, 45 and 2, in the order of the priorities above |
| `cooldown`, `group` | Seconds of rest afterwards, shared by the triggers of a group |
| `repeat` | In a pack for every mission: the same words may come back within twenty minutes |
| `show` | Leave the mission's message on the screen as well |

The flag `quiet` silences the packs for every mission.

## For other plugins

[`Radio.cs`](Radio.cs) is the way in: ask `Radio.Listens("my event")`, then `Radio.Raise(...)`. `Radio.Talking` says whether a
line is being spoken.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
python3 tests/check_story.py
dotnet run --project src/radio-director/check/rules missions src/radio-director/packs/drones/script.json
dotnet run --project src/radio-director/check/battle
check/run.sh <game folder>
```

`tests/check_story.py` finds messages, units and flags that a mission doesn't have, and messages that nobody would speak. The
second one tries the rules of who speaks when. `check/run.sh` patches the real game's code and sends messages through the
stories; it needs Mono.
