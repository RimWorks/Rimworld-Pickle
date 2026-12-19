# Built-in steps

Pickle ships these steps. Write your own for anything your mod does; see the
[authoring guide](authoring.md).

`{string}` takes a quoted value. `{int}` takes a whole number. `{word}` takes a bare
word. The keyword you write in a feature file does not have to match the table below,
because Pickle matches on the expression text alone.

## Defs

| Step | Does |
| --- | --- |
| `def {string} exists` | Finds a def by name in any database |
| `no def {string} exists` | Checks nothing owns that name. Use it on a def a patch removes |
| `def {string} of type {string} exists` | Names the database, for when two share a def name |
| `def {string} field {string} is {string}` | Reads a field or property. Dotted paths walk into nested objects |
| `def {string} costs {int} {string}` | Counts a thing in the def's `costList` |
| `def {string} stat {string} is {float}` | The stat value the game computes, made without stuff |
| `def {string} raw stat {string} is {float}` | The `statBases` entry exactly as the XML sets it |
| `def {string} is defined by mod {string}` | Matches the mod name or its packageId |
| `def {string} was patched by mod {string}` | Names the mod whose XML patch changed the def |
| `def {string} was patched` | Checks any mod patched it |
| `no def {string} was patched` | Checks no mod patched it |

**These need no save.** A scenario with no `the save ... is loaded` step runs at the main
menu, where the def database is already built. The five scenarios in `def-steps.feature`
finish in about 1.4 seconds together, against 10 to 15 seconds for a single scenario that
loads a fixture. An XML-only mod can test everything it ships this way.

`stat` and `raw stat` answer different questions. `raw stat` reads the `statBases` entry
and fails when the def has none. `stat` reads what the game computes, which falls back to
the stat's own default when the def never lists it. Use `raw stat` to prove a patch wrote
a value, and `stat` to prove the game uses it.

A lookup that misses searches every database for close matches, so a typo comes back as
`closest matches: Wall (ThingDef), Walls (DrawStyleCategoryDef)` rather than a bare miss.

RimWorld records that a patch touched a def but never which mod did it, and it drops every patch object
once loading ends. Pickle reads the patch tree just before the patches run, matches each
xpath against the document, and keeps only the operations that changed something. The three
`was patched` steps accept a def name held by two databases, because a patch targets a name
rather than a type.

This needs Harmony or Concord loaded before the game applies XML patches. When that did not
happen the steps fail and say so, instead of reporting every def as unpatched.

## Mods

| Step | Does |
| --- | --- |
| `mod {string} is loaded` | Matches by name or packageId, the same rule `@requires:` uses |
| `mod {string} is not loaded` | Proves a conflict guard fired |
| `mod {string} loads before {string}` | Checks the first mod's load order index comes before the second's |
| `mod {string} loads after {string}` | The same check, read the other way |

**These need no save.** RimWorld settles which mods loaded, and in what order, before a
game exists. These run at the main menu, like the def steps.

A miss lists every loaded mod in load order, the way a def miss lists close matches.

## Language

| Step | Does |
| --- | --- |
| `the language is set to {string}` | Switches the active language by folder prefix and waits for the reload |
| `the language is {string}` | Checks which language is active |

Switching the language reloads the game's play data, which clears the loaded game. A scenario
that switches language cannot also use a fixture, and cannot be tagged `@same-world`.

## Fixtures

| Step | Does |
| --- | --- |
| `the save {string} is loaded` | Loads a fixture from any mod's `Pickle/Fixtures/`. Tag the scenario `@same-world` to reuse the world the previous scenario left |
| `the save file {string} is loaded` | Loads a save file instead of a shipped fixture. Pickle reads a bare name from the saved games folder, uses a rooted path as written, and adds `.rws` when you leave it off. Use it to load a file the scenario wrote with `I save and reload as {string}` |
| `I record the save {string} for the mod {string}` | Writes the running game as a fixture of that name into the folder it loads from, the same way **Save fixture** does. Replaces a recorded save of that name. Logs the full path it wrote. Takes the mod's name or packageId. Fails, listing the mods that have a suite, when the mod is not loaded or has no suite. See [authoring](authoring.md#where-pickle-writes-a-recorded-fixture) |

Most scenarios start here. Loading a save reloads the Unity scene, so read game state
again afterwards.

## Save and reload

| Step | Does |
| --- | --- |
| `I save and reload` | Saves the running game, loads it straight back, and deletes the file |
| `I save and reload as {string}` | Same, into a named save you can open afterwards |
| `the save round trips` | Saves and reloads, then fails if anything hit the error log during the trip |

These catch a broken `ExposeData`, which is the most common way a mod loses state. Put
your normal checks after the reload and they test the saved copy instead of the live one.

`the save round trips` only counts errors logged during the trip itself, so an error from
earlier in the scenario does not fail it. Use `no errors were logged` for that.

A reload replaces every object in the game. Steps that look a pawn up by name work
unchanged, because they resolve the name each time. Anything a step of your own stored
with `ctx.Set<T>()` still points at the old game and needs setting again.

## World setup

| Step | Does |
| --- | --- |
| `a colonist {string} exists` | Finds the named colonist, or spawns one |
| `{int} {string} is spawned at the stockpile` | Spawns items into the first stockpile |
| `a {string} is built at ({int}, {int})` | Places a finished building at a map cell |
| `I spawn a {string} pawn at ({int}, {int})` | Spawns any `PawnKindDef`: an animal, a raider, or an anomaly entity |
| `research {string} is finished` | Marks a research project complete |
| `game speed is {word}` | Sets the speed: `paused`, `normal`, `fast`, `superfast`, `ultrafast` |
| `the game pauses on load` | Turns on the pause on load option, so a save loaded after it starts paused. Restored after the scenario, never saved |

## Storyteller and wealth

| Step | Does |
| --- | --- |
| `the storyteller is {string}` | Checks `Find.Storyteller.def` |
| `I set the storyteller to {string}` | Swaps the def on the live storyteller |
| `the difficulty is {string}` | Checks `Find.Storyteller.difficultyDef` |
| `colony wealth is above {float}` | Checks total colony wealth |
| `colony wealth is below {float}` | |
| `colony wealth in {word} is above {float}` | Checks one category: `items`, `buildings`, or `floors` |

The wealth steps force a recount before reading. `WealthWatcher` only recounts on its own
every 5000 ticks, so a check straight after a spawn would still see the old number.

## Shaping a colonist

| Step | Does |
| --- | --- |
| `{string} has backstory {string}` | Forces the adulthood backstory |
| `{string} has childhood {string}` | Forces the childhood backstory |
| `I give {string} the trait {string}` | Adds a trait |
| `I give {string} the trait {string} at degree {int}` | Adds a degreed trait, such as a level of Psychopath |
| `I take the trait {string} from {string}` | Removes a trait |
| `{string} is {int} years old` | Sets biological age |
| `{string} gender is {word}` | `male` or `female` |
| `{string} body type is {word}` | Sets the body type, such as `Fat`, `Thin` or `Hulk`, and redraws the pawn |
| `{string} body is drawn from {string}` | Checks the texture path the pawn's body is drawn with |
| `{string} has {word} passion for {string}` | `none`, `minor` or `major` |
| `{string} can do {string}` | Checks a work type is enabled |
<!-- RimWorld calls a work type a pawn refuses "disabled", so Google's "turn off"
     wording would name the wrong thing. -->
<!-- vale Google.WordListCase = NO -->
| `{string} cannot do {string}` | Checks a work type is disabled |

A generated colonist is random, so a scenario that needs one to cook, craft, or shoot
should say so rather than hope. Backstories and traits both disable work. A test that only
set a skill level can still meet a pawn that refuses the job.

Changing a backstory or trait drops the pawn's disabled-work cache, so the new
capabilities apply straight away.
<!-- vale Google.WordListCase = YES -->

The body type is a def name, one of `Male`, `Female`, `Thin`, `Fat`, `Hulk`, `Child` or
`Baby`, and it is separate from the gender. A female pawn can be `Fat`. The step sets what
you ask for and does not check the age against it. An unknown name fails and lists the body
types the game has. The pawn is redrawn, and `body is drawn from` and `apparel ... is drawn
from` read the texture path the game then draws with, such as
`Things/Pawn/Humanlike/Bodies/Naked_Fat`. The game appends the body type to a worn apparel's
texture, for example `Things/Pawn/Humanlike/Apparel/ShirtBasic/ShirtBasic_Fat`.

The game can choose the body type again. Adding or removing a Biotech gene that carries one,
such as `Body_Fat`, `Body_Thin` or `Body_Hulk`, replaces it, and so does a child growing
up. Set it after the genes and the age.

## Simulation

| Step | Does |
| --- | --- |
| `I wait {int} ticks` | Advances the game. Fast mode drives ticks directly, so a long wait costs no real time |
| `I draft {string}` | Drafts a colonist |
| `I undraft {string}` | Undrafts a colonist |
| `I kill {string}` | Kills a pawn |
| `incident {string} fires` | Fires an incident with default points |
| `incident {string} fires with {int} points` | Fires an incident at a set threat level |
| `{string} is drafted` | Checks the pawn is drafted |
| `{string} has job {string}` | Checks the pawn's current job def |
| `{string} is dead` | Checks the pawn is dead |
| `a letter {string} has arrived` | Checks a letter whose label contains the text |
| `the engine is alive` | Checks the game is still running and ticking |

The three pawn checks wait for the state to settle before they report. RimWorld assigns
much of a pawn's state on the next think cycle, so a check that fired at once would race
the game.

## Performance

| Step | Does |
| --- | --- |
| `the last {int} ticks average under {float} ms` | Fails when the mean tick cost is over the budget |
| `no tick in the last {int} took more than {float} ms` | Fails on a single slow tick, which is the hitch a player notices |

Both read the most recent ticks Pickle drove itself, so they only measure in fast mode. A
watch-mode scenario leaves the tick loop to the game and the step says so.

Fewer samples than you asked for fails the step. A budget over 2000 ticks that only saw
12 of them has measured nothing, and a pass there would be worse than a failure.

The first ticks after a fixture load are expensive, because caches are cold and pathing
grids rebuild. Spend a warmup wait first, then measure:

```gherkin
Given the save "test-colony" is loaded
When I wait 600 ticks
When I wait 2000 ticks
Then the last 2000 ticks average under 4 ms
```

The window covers the most recent 2000 ticks, so the warmup falls outside it.

An absolute budget depends on the machine. Pick one from a real failure rather than a
guess. Assert a deliberately tiny budget, read the actual mean out of the message, then
set the real number. Every run writes its numbers to `summary.json`, so a pipeline can
watch the trend instead.

## Waiting

| Step | Does |
| --- | --- |
| `I wait for letter {string}` | Waits for a letter whose label contains the text |
| `I wait for {string} to have job {string}` | Waits for the pawn to take a job def |
| `I wait for a {string} to exist` | Waits for a thing def to appear on the map |
| `I wait for research {string} to finish` | Waits for a research project to complete |
| `I wait until {string} is drafted` | Waits for the pawn to be drafted |
| `I wait until {string} reaches the stockpile` | Waits for the pawn to stand inside a stockpile zone |
| `I wait until {string} stops moving` | Waits for the pawn to finish walking, however far it is |

Each of these gives up after 30 seconds and fails with the state it found. Prefer them
over `I wait {int} ticks`. A tick count is a guess about how long the game needs, and the
guess breaks on a faster machine.

## Pawn state

| Step | Does |
| --- | --- |
| `{string} is downed` | Checks the pawn is downed |
| `{string} is healthy` | Checks the pawn is neither downed nor in need of tending |
| `{string} has hediff {string}` | Checks the pawn carries a hediff def |
| `{string} health is above {int} percent` | Checks the pawn's summary health |
| `{string} is given hediff {string}` | Adds a hediff to the pawn |
| `{string} is cured of hediff {string}` | Removes every hediff of that def |
| `I heal {string}` | Removes every hediff, for a scenario that needs a well pawn |
| `{string} has no hediffs` | Checks the pawn carries none at all |
| `{string} has no hediff {string}` | Checks one def is absent |
| `{string} attacks {string}` | Drafts the pawn and orders a forced melee attack |
| `I order {string} to ({int}, {int})` | Sends the pawn to a cell and fails if it cannot reach |
| `I order {string} to the stockpile` | Sends the pawn to the first stockpile, without naming a cell |
| `I order {string} to the far side of the map` | Sends the pawn to the furthest cell it can reach |
| `{string} needs {string} is below {int} percent` | Checks a need level, such as `Food` |
| `{string} needs {string} is set to {int} percent` | Sets a need level |
| `{string} mood is above {int} percent` | Checks the pawn's mood |
| `{string} has skill {string} at level {int}` | Checks a skill level |
| `{string} skill {string} is set to level {int}` | Sets a skill level |
| `{string} has trait {string}` | Checks the pawn has a trait def |
| `{string} is carrying {int} {string}` | Counts a thing def across the pawn's hands and inventory |
| `{string} is carrying nothing` | Checks the pawn holds no items. A generated colonist often starts with drugs, so this rarely holds for a fresh one |

When one of these fails it reports what the pawn actually had. A failed skill check names
the real level, and a failed carry check lists everything the pawn holds.

## Surgery and body parts

| Step | Does |
| --- | --- |
| `{string} is missing {string}` | Checks a body part is gone |
| `{string} is not missing {string}` | Checks it is still there, which is how an install proves it restored one |
| `{string} has hediff {string} on {string}` | Checks a hediff sits on a named part |
| `{string} has no hediff {string} on {string}` | Checks that part is clear |
| `{string} is given hediff {string} on {string}` | Adds a hediff to a named part, with no recipe involved |
| `I amputate {string} from {string}` | Cuts a part off the pawn |
| `I install {string} on {string} of {string}` | Runs a surgery recipe at once, with no doctor |
| `I queue surgery {string} on {string} of {string}` | Adds the surgery to the pawn's bill stack for a doctor to do |
| `{string} has {int} surgeries queued` | Counts the queue without waiting |
| `I wait for surgery {string} on {string} to finish` | Waits for the bill to leave the queue |

Name a part the way the game labels it: `left shoulder`, `right kidney`, `heart`. The
`defName` and the plain label work too. But `shoulder` on a human matches two parts, so the
step fails and names both rather than picking one.

`I amputate` deals the same `SurgicalCut` damage `Recipe_RemoveBodyPart` does, so cutting a
vital part kills the pawn. `I install` calls the recipe's own worker with no `billDoer`. That
is the path the game takes when nobody performs the operation. It restores the part, drops the
old one on the floor, then adds the hediff.

A recipe that cannot reach the part you named fails with the parts it can reach. That check
catches the most common mistake, which is naming the part a prosthetic replaces instead of the
one it attaches to. `InstallSimpleProstheticArm` goes on the shoulder, not the arm.

**A queued surgery needs a whole colony.** The pawn walks to a medical bed on its own, but
only once a doctor is free. So the scenario needs a second colonist who can doctor, a medical
bed, and the ingredients the recipe lists. A surgery has no finished event, so
`I wait for surgery` watches the bill leave the queue. The game also drops a bill it decides
is impossible. Assert the result afterwards rather than trusting the wait alone. On failure
the step reports whether a doctor could take the job and whether the map had a medical bed.

## Thoughts and social

| Step | Does |
| --- | --- |
| `{string} has thought {string}` | Checks a memory or a situational thought |
| `{string} has no thought {string}` | Checks the thought is absent |
| `{string} thought {string} mood offset is {float}` | The mood that one thought contributes |
| `{string} is given thought {string}` | Adds a memory |
| `{string} is given thought {string} about {string}` | Adds a social memory aimed at another pawn |
| `{string} opinion of {string} is {int}` | Checks an exact opinion |
| `{string} opinion of {string} is above {int}` | Checks the opinion is higher |
| `{string} opinion of {string} is below {int}` | Checks the opinion is lower |
| `I remember {string} opinion of {string}` | Records an opinion so a later step can compare against it |
| `{string} opinion of {string} rose` | Checks the opinion is higher than the remembered one, which holds the pawn's random traits constant |
| `{string} and {string} are {string}` | Checks whether two pawns hold a relation def |
| `I make {string} and {string} {string}` | Adds a direct relation between two pawns |

`{string} mood is above {int} percent` only sees the total. These steps see one thought at a
time, which is what a mod that adds or changes a thought needs.

A failed opinion check prints the full breakdown from the game, so `expected above 20, got
-14` also names the insult that cost the 30 points.

**A social thought moves opinion, not mood.** Asking for its mood offset fails and says so.
`Insulted` is social. `AteWithoutTable` is a mood memory. Some social thoughts also make a
separate mood thought, and `Insulted` makes `InsultedMood`.

A situational thought is recalculated on an interval, not on the change that caused it. So
`has thought` waits for the state to settle. A memory lands at once.

`is given thought` can fail to do anything at all. A nullifying trait or precept silently
throws the memory away. So the step proves the memory landed. When it did not, the failure
lists every thought the pawn holds.

`I make` refuses a relation the game derives rather than stores. `Sibling` follows from two
`Parent` relations, so set those instead.

## World conditions

| Step | Does |
| --- | --- |
| `the weather is {string}` | Checks the current weather def |
| `I set the weather to {string}` | Changes the weather at once |
| `the season is {word}` | Checks the season at this map's tile |
| `I set the season to {word}` | Moves the calendar until the season matches |
| `the hour is {int}` | Checks the local hour, 0 to 23 |
| `I set the hour to {int}` | Moves the clock forward to that hour |
| `it is {word}` | `day` or `night`, from the game's own sun glow |
| `the temperature at ({int}, {int}) is above {int}` | Reads one cell in Celsius |
| `the temperature at ({int}, {int}) is below {int}` | |
| `the outdoor temperature is above {int}` | Reads the map's outdoor temperature |
| `the outdoor temperature is below {int}` | |

**The time steps move the calendar and nothing else.** No plant grows. No meal rots. No pawn
gets hungry. The runner drives about 1200 ticks a second, and one season is 900000
ticks. So real elapsed time is not on offer, and these steps set the date instead.

Use them to test code that reads the date. Do not use them to age anything.

`I set the weather` changes `curWeather` at once. The sky blends over the next few seconds,
so code that reads the perceived weather still sees the old one. A failure prints both.

Not every tile has four seasons. An equatorial tile reports `PermanentSummer` all year, and
`I set the season` then fails and names the seasons that tile really sees. The `test-colony`
fixture is one of those tiles.

## DLC content

| Step | Does |
| --- | --- |
| `the ideo has precept {string}` | Checks a precept on the player ideo |
| `the ideo has no precept {string}` | Checks a precept is absent |
| `I start ritual {string}` | Starts a ritual directly, skipping the begin dialog |
| `a ritual {string} is running` | Checks a ritual lord is active on the map |
| `I give {string} the title {string}` | Grants an Empire title. No rewards, no letter |
| `{string} has title {string}` | Checks a pawn holds a title |
| `{string} psylink level is {int}` | Checks psylink level |
| `the {string} at ({int}, {int}) is studiable` | Checks the thing can be studied now |
| `the {string} at ({int}, {int}) study knowledge is above {float}` | Reads knowledge gained so far |
| `I contain {string} on the platform at ({int}, {int})` | Puts a spawned entity on a holding platform |
| `the platform at ({int}, {int}) holds {string}` | Checks which entity a platform holds |
| `the platform at ({int}, {int}) is empty` | Checks a platform holds nothing |

**Tag a DLC scenario with `@requires:`.** Pickle skips a scenario tagged
`@requires:Ideology` when Ideology is not loaded. Without the tag the scenario fails, which
reads as a broken mod rather than a missing expansion.

The tag matches a mod name or a `packageId`, so `@requires:Royalty` and
`@requires:brrainz.harmony` both work. Use it for your own dependencies too, not only for
expansions.

A failed precept check lists every precept the ideo holds. That is how you learn the real
name of one, because a generated ideo picks its own. A failed ritual start does the same for
rituals and marks the startable ones. A ritual with no target filter runs only from an
obligation the game raises. No step can start one, and `Festival` is such a ritual.

## Zones and construction

| Step | Does |
| --- | --- |
| `I designate a {string} from ({int}, {int}) to ({int}, {int})` | Places blueprints over a rectangle |
| `I use the build designator for {string} at ({int}, {int})` | Places one blueprint through the real `Designator_Build` |
| `a blueprint for {string} is at ({int}, {int})` | Checks a blueprint stands at a cell |
| `I create a stockpile from ({int}, {int}) to ({int}, {int})` | Makes a stockpile zone |
| `a stockpile covers ({int}, {int})` | Checks a cell is in a stockpile |
| `I wait for the {string} at ({int}, {int}) to be built` | Waits for the real building to appear |

`I designate` places blueprints itself. `I use the build designator` goes through the real
`Designator_Build`, so a mod's own placement rules run and a refusal reports the game's
reason. Prefer the designator when you test whether a colonist may build there at all.

`a {string} is built at ({int}, {int})` places a finished building. It never exercises a
blueprint, a frame, or the hauling and construction jobs. `I designate` places what the
architect menu places, so a colonist has to fetch material and do the work.

Construction has no finished event, so `I wait for the ... to be built` watches the cell.
A failure reads the frame and reports what it still needs, such as
`a frame stands there at 40%, needing 5 WoodLog`.

A stockpile skips any cell that already belongs to a zone or holds something a zone cannot
cover, such as a wall. The game's own designator does the same. The step fails only when
every cell in the rectangle is unusable.

## Stats

| Step | Does |
| --- | --- |
| `{string} stat {string} is {float}` | Checks a pawn's stat value |
| `{string} stat {string} is above {float}` | Checks a pawn's stat is higher |
| `{string} stat {string} is below {float}` | Checks a pawn's stat is lower |
| `the {string} at ({int}, {int}) stat {string} is {float}` | Checks a stat on a thing at a map cell |

A `StatPart` or a `StatWorker` patch changes the number without changing the def, so no
other check can see one. Write the value as a whole number or with decimals; both work.

An exact check allows 0.01, or 0.1% of the expected value when that is larger. A flat
tolerance breaks on `MarketValue` in the thousands, and a relative one breaks near zero.

A failure prints the stat breakdown and attaches the full version to the report, so you
see which part moved the number. When the stat does not apply to the thing you asked
about, the failure says so. The value you are reading is then the def default.

## Weapons and apparel

| Step | Does |
| --- | --- |
| `I equip {string} with {string}` | Makes the weapon and puts it in the pawn's hands |
| `I equip {string} with {string} made of {string}` | Same, with the stuff named |
| `I dress {string} in {string}` | Makes the apparel and wears it |
| `I dress {string} in {string} made of {string}` | Same, with the stuff named |
| `I strip {string}` | Drops every weapon and worn item at the pawn's feet |
| `I destroy the gear of {string}` | Removes the same items without leaving them on the map |
| `{string} is wielding {string}` | Checks the equipped weapon |
| `{string} is wielding nothing` | Checks the pawn holds no weapon |
| `{string} is wearing {string}` | Checks worn apparel for a def |
| `{string} apparel covers {string}` | Checks a body part group is covered |
| `{string} apparel {string} is drawn from {string}` | Checks the texture path a worn apparel def is drawn with |

`{string} is carrying {int} {string}` only counts hands and inventory. A weapon and worn
apparel live in different places, so none of this was reachable through it.

Naming no stuff for something built from stuff picks the default, the same as
`I spawn a {string} at`. Stuff changes apparel stats, so name it when the numbers matter.

A pawn missing the body part fails the step and says so. A clash on the same apparel layer
is not a failure: the game drops the item already there, the same as it does in play.

`apparel covers` reads everything the pawn wears, not only what you dressed it in. A
generated colonist arrives in a shirt and pants, so `Legs` is covered before you start.

## Bills and work

| Step | Does |
| --- | --- |
| `I add bill {string} to the {string}` | Adds a recipe to the first bench of that def |
| `I add bill {string} to the {string} at ({int}, {int})` | Adds it to the bench at a cell |
| `the {string} has {int} bills` | Counts the bill stack without waiting for anything |
| `I set {string} priority {string} to {int}` | Sets a work type priority |
| `{string} priority {string} is {int}` | Checks one |
| `I wait for bill {string} to finish` | Waits for the recipe's product to appear |

Setting a priority turns manual priorities on first. The game keeps only 0 or 3 while they
are off, so `to 1` would read back as 3. A work type the pawn cannot do fails the step
instead of quietly staying at 0.

A bill has no finished event. `I wait for bill` reads the product count first and waits for
it to rise, so a map that already holds some still works. It allows 120 seconds, because a
craft needs real work done by a real pawn. A recipe that makes its output through
`specialProducts`, like `Make_StoneBlocksAny`, has no fixed product to count, and the step
says so rather than waiting out the clock.

An end to end craft is worth writing. Pickle seeds the game before each scenario, so the
same colonist makes the same choices every run.

## Map and things

| Step | Does |
| --- | --- |
| `a {string} exists` | Waits for at least one thing of a def to be on the map |
| `no {string} exists` | Checks no thing of a def is on the map |
| `{int} {string} exist` | Counts a thing def across the map, stacks included |
| `a {string} is at ({int}, {int})` | Checks a thing def occupies a cell |
| `no {string} is at ({int}, {int})` | Checks a thing def does not occupy a cell |
| `cell ({int}, {int}) is empty` | Checks a cell holds no things |
| `I spawn a {string} at ({int}, {int})` | Spawns a thing at a cell |
| `I destroy the {string} at ({int}, {int})` | Destroys the first matching thing at a cell |
| `I set the terrain from ({int}, {int}) to ({int}, {int}) to {string}` | Paints a floor over a rectangle, no build job |
| `the terrain at ({int}, {int}) is {string}` | Checks the floor a pawn walks on in that cell |
| `the stockpile holds {int} {string}` | Counts a thing def in the first stockpile zone |

A cell outside the map fails with the map size, so a wrong coordinate does not read as a
missing object.

## Camera

| Step | Does |
| --- | --- |
| `I move the camera to ({int}, {int})` | Jumps the camera to a cell |
| `I move the camera to {string}` | Jumps the camera to a pawn |
| `I pan the camera to ({int}, {int})` | Pans there instead of cutting, which reads better on film |
| `I follow {string}` | Keeps the camera on a pawn every frame until you stop |
| `I stop following` | Releases the camera |
| `I zoom in` | One step closer |
| `I zoom out` | One step further |
| `I zoom all the way in` | Closest view |
| `I zoom all the way out` | Widest view |
| `I zoom the camera to {float} cells` | Exact zoom, in half-visible-height cells, past the player's own limit |
| `the camera is zoomed to {float} cells` | Checks the exact zoom |
| `the camera is looking at ({int}, {int})` | Checks the camera cell |
| `the camera can see {string}` | Checks the pawn is inside the view |

RimWorld has no follow of its own, so Pickle steers the camera once per rendered frame
while a follow is active.

**Every step here drives the colony camera, not the world one.** `Find.CameraDriver` keeps
working while the world map or a mod's orbital view is on screen. These steps used to pass
while moving nothing you could see, so a control built on one read as a clean negative. They
now refuse when `WorldRendererUtility.WorldRendered` is true, and say why. A follow parks the
camera for as long as the world view stays open.

## World camera

| Step | Does |
| --- | --- |
| `I open the world view` | Puts the planet on screen and waits for it |
| `I close the world view` | Goes back to the colony |
| `I move the world camera to tile {int}` | Jumps the planet camera to a tile |
| `I zoom the world camera in` | One step closer |
| `I zoom the world camera out` | One step further |
| `I zoom the world camera all the way in` | Closest view |
| `I zoom the world camera all the way out` | Widest view |
| `I turn the world camera north up` | Turns the planet so north is up |
| `the world camera is looking at tile {int}` | Checks the centered tile |
| `the world camera is zoomed all the way {word}` | Checks the zoom end, `in` or `out` |

These are the mirror of the Camera section. They refuse when the world map is not on screen,
for the same reason the colony steps refuse when it is.

Zoom and rotation are animated, so each step waits for the camera to stop moving before it
returns. A camera that never settles fails the step after 5 seconds.

Pickle reads the centered tile off `CurrentlyLookingAtPointOnSphere`, not off the screen, so
the assert works without anything being drawn. RimWorld has no public way to turn a direction
into a tile, so Pickle scans the grid for the closest one.

## Alerts and messages

| Step | Does |
| --- | --- |
| `alert {string} is active` | Waits for an alert whose label contains the text |
| `alert {string} is not active` | Checks no active alert matches the text |
| `a message {string} was shown` | Waits for a toast message containing the text |
| `I dismiss letter {string}` | Removes a matching letter from the stack |
| `no letters are pending` | Checks the letter stack is empty |

## Interface

| Step | Does |
| --- | --- |
| `the main menu is open` | Quits to the main menu if a game is loaded, then waits for `UIRoot_Entry`. The way into the `Page_` stack |
| `I click {string}` | Clicks a tagged widget |
| `I click button {string}` | Clicks a vanilla button by label. Pickle tags those for you |
| `I click button keyed {string}` | Clicks a button by the translation key its label comes from, so the scenario runs in any language |
| `I click gizmo {string}` | Runs a gizmo on the current selection |
| `I hover {string}` | Moves the pointer onto a tagged widget |
| `I press key {string}` | Sends a key into the game's `OnGUI` pass, so `Event.current` sees it. Accepts `Escape`, `Return`, `Space`, `Tab`, `Delete`, `Backspace`, a letter, or a digit |
| `I select {string}` | Selects a pawn or thing by name |
| `I open the {string} tab` | Opens a main tab by def name or label |
| `I open the research tab {string}` | Opens the research window and selects one of its tabs by def name |
| `the research window is on the tab {string}` | Checks the selected tab, and that it would draw its projects |
| `the research window lists the project {string}` | Checks a project is listed on the selected tab |
| `I close all dialogs` | Closes every open window |
| `the screen is clear` | Closes every window Pickle does not own. Drops every window that opens afterwards, the scenario's own included, until the scenario ends. Use it before a scenario clicks the map, a gizmo, or the main tab bar. Lift it with `windows are allowed to open again` before a click meant to open a window |
| `windows are allowed to open again` | Lets the game open its own windows again, before the scenario ends |
| `a window {string} is answered with {string}` | Clicks the named button on a window of that type whenever it opens, instead of suppressing it. Match the simple type name exactly, as in `Dialog_MessageBox`. Place it before `the save {string} is loaded` to answer a window another mod opens during the load, which is the case a dropped window never answers. Forgotten when the scenario ends. Some mods store your answer in the save. Vanilla Expanded Framework does this for an ignored faction, so a scenario that saves after answering writes that state into the file |
| `the interface scale is {int} percent` | Sets `Prefs.UIScale` the way the Options page does: clears the measured label widths, lets the GUI space follow, and lays the open windows out again. Restored after the scenario, never saved. A click at a scale other than 100 is the only one that exercises the tag store's conversion |
| `window {string} is open` | Checks a window type is open |
| `window {string} is closed` | Checks a window type is closed |
| `window {string} shows a label containing {string}` | Waits for a window of that type to draw a `Widgets.Label` whose text contains the text |
| `window {string} shows no label containing {string}` | Waits for a window of that type to draw a label. Then checks that no label from that frame contains the text |
| `the inspect pane shows {string}` | Checks the selected thing's label |
| `I open the {string} inspect tab` | Opens an inspect tab on the selected thing. Names the tab by its type name or its label key |
| `the {string} inspect tab is open` | Checks which inspect tab the pane has open |
| `no errors were logged` | Fails if the game logged an error during the scenario |
| `no errors were logged while the game started` | Fails if the game logged an error before Pickle ran its first scenario of the process, and lists each one. Pickle keeps that list for the life of the process, so a scenario that runs later reads the same list. It skips the engine noise `no errors were logged` skips. It reads each error from the start of the process, including one logged before Pickle loaded. It reads only errors that go through the game's log, so it misses text a mod writes straight to stdout. The game keeps its last 1000 messages until RimLogging starts, and the step cannot read an older one. The game also folds a repeated message into one entry. An error still waiting in RimLogging's background queue when the first scenario starts counts for that scenario instead. The failure lists the first 50 errors and gives the full count |
| `a warning matching {string} was logged` | Checks at least one warning contains the text |
| `no warning matching {string} was logged` | Checks no warning contains the text |
| `{int} warnings matching {string} were logged` | Checks an exact count, for a step that should warn once and not twice |
| `Pickle logs a warning for its own tests` | Logs one warning from Pickle's own assembly, for asserting on attribution |
| `a warning from mod {string} was logged` | Checks at least one warning is attributed to a mod. Takes a name or a packageId |
| `no warnings from mod {string}` | Checks no warning is attributed to a mod |
| `I take a screenshot {string}` | Captures a screenshot and attaches it to the report |

No step here moves the real pointer, so none need a display or a focused window. The click
and hover steps make the widget at the target rect report the event itself, which covers
anything built on `Widgets.ButtonInvisible` or `Widgets.ButtonInvisibleDraggable`. The second
one is how `Widgets.CheckboxLabeled` toggles, so a click in the full rect of a checkbox ticks
or clears it. A widget that does its own `Event.current` hit test is out of reach, and the step
fails naming the rect it resolved. `I press key` goes
into the game's `OnGUI` pass, so code polling `Input.GetKeyDown` never sees it.
See [running tests](running.md).

The two inspect tab steps are the pane below the main tabs, not the main tabs
themselves. They need exactly one thing selected, because that selection is what
decides which tabs exist. Name a tab by its type name, such as `ITab_Pawn_Gear`, or
by its label key, such as `TabGear`. The short form of either works too, such as
`Gear`. All three are identifiers, so a scenario keeps working under a language mod.
The label a player reads never matches. A name that fits two tabs fails and asks for
the full type name.
The research window draws its tabs as tab records, not as buttons, so `I click button` never
finds one. `I open the research tab` runs the tab's own click action instead, and takes the
`ResearchTabDef` name, so it works in any language. That is how a mod that adds a research
tab checks its projects sit inside it. The two checks read what the window would draw, the
selected tab and its listed projects, rather than the picture of it.

Vanilla warns constantly, so there is no blanket `no warnings were logged`. Every warning
step names a substring, and a warning never fails a scenario on its own the way an error
does.

## Dev mode

| Step | Does |
| --- | --- |
| `dev mode is enabled` | Turns on developer mode |
| `god mode is enabled` | Turns on developer mode and god mode |
| `god mode is disabled` | Turns off god mode |
| `the debug actions menu builds` | Builds RimWorld's debug action graph and fails when any mod's `[DebugAction]` cannot bind, which would hide every mod's actions |
| `I trigger debug action {string}` | Runs a debug action by name |
| `I trigger debug action {string} in category {string}` | Runs a debug action from one category |

A debug action is a static method that carries the `[DebugAction]` attribute. Pickle calls
the method directly, so the debug menu never opens. Any mod's actions work too, because
Pickle scans every loaded assembly.

An action that takes a target, such as a map cell or a pawn, cannot run this way. Pickle
fails that step and names the arguments the action wanted. An unknown name fails with up to
five close matches.

## Tagging your own widgets

`I click {string}` resolves a tag you set while drawing:

```csharp
PickleUI.Tag("my-button", buttonRect);
```

Vanilla buttons need no tagging. Pickle records them by label, so
`I click button "Research"` works out of the box.

A label is whatever the game drew, in the player's language: `I click button "Research"`
finds nothing on a French client, where the button reads `Recherche`. Name the translation
key instead, and the scenario runs anywhere:

```gherkin
When I click button keyed "Research"
```

The key is the one the drawing code translates, vanilla's own or your mod's. When no
translation is loaded for it the step fails and names the active language.

Pickle also records the text of every string `Widgets.Label` a window draws. That covers the
`TaggedString`, `LabelFit`, and `LabelEllipses` forms and the labels of buttons and checkboxes,
but not a label drawn from a `GUIContent`. The label steps read it, and a step of your own can call
`PickleUI.LabelsDrawnBy(window)` for the list one window drew in the last frame. Only what
drew in that frame is there, so the labels of a tab the window is not showing are not in it.
