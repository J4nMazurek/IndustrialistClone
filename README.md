# IndustrialistClone

A factory-building game in Unity 6 (URP), inspired by Industrialist. Everything happens in one scene: `Assets/Scenes/GameScene.unity`.

## Where to change things

Almost everything can be changed in the Inspector. Hover over a value to see what it does. Most values also change the game while you play, but Unity forgets those changes when you stop. A value that is only read when the game starts says so in its tooltip.

### In the Hierarchy

| I want to change... | Object |
|---|---|
| Temperature, power, weather, day length and the money you start with: the numbers the rules use | **World > Game rules** (*Power > Steps Per Hop* is how fast power moves) |
| How many steps undo remembers | **World** |
| How thick wires are, and their material | **World > Models** |
| How quickly machines start, stop and glow | **World > Machine animations** |
| Smoke, steam, dust and sparks of working machines | **World > Machine effects** (the look of the particles is on *Clouds* and *Sparks*). *Blast* is the wall of smoke under a rocket, and *Push* on the effect of a building blows it to one side |
| How soon a pipe looks for a long way around | **Construction tools > Pipe Tool**, *Far Search Delay* |
| The light of fires and lamps | **World > Machine effects > Lights** |
| The beam of the floodlights: angle, tilt, brightness, how many shine at once | **World > Machine effects > Floodlights** (reach and colour are on the building, under *Effects*) |
| The sound of the siren (still empty) | **World > Alarm sounds** |
| The drop of a building when you place it | **World > Placement effects** |
| Sounds of building, and how loud they are | **World > Placement effects > Sounds** |
| Dust when you place or delete something | **World > Placement effects > Dust** |
| The sign above machines without power | **World > No power signs** |
| Operate mode: how fast levers, needles, doors and lamps move, and the colours of lamps | **World > Operating** (*Machine Operating*) |
| Aiming at buttons and levers: reach, how precise it has to be, speed of the mouse, how much a joystick is pulled straight, sounds | **World > Operating** (*Control Hand*) |
| Manuals: the keys, how far you can carry one, their sounds | **World > Operating** (*Manual Reader*) |
| How dark it is indoors | **World > Operating** (*Indoors*) |
| The colours of the screens on machines, and how often they change | **World > Operating > Screens** |
| The lamps in buildings | **World > Operating > Room lights** |
| The hum and the alarm of a big building | **World > Operating > Room sounds** |
| How building, wiring, piping, deleting and copying feel | **Construction tools** (one component per tool, clicks and drags are on *Tool Pointer*) |
| Colours of the ghosts, the box, the ring and the preview wire | **Construction tools** (*Placement Preview*) and its children |
| The x-ray view: darkness, colours, sizes, pulses, items in the pipes | **Construction tools > X-ray view**. The legend has its own copy of the colours in `GameHUD.uss`. |
| How long notices and the money of a delivery stay, how many recipes can be pinned, the steps of the clock | **UI** |
| The FPS limits in the pause menu, and which settings a new player starts with | **UI** (*Settings*) |
| How often the game saves by itself, and how many of those it keeps | **Saves** |
| Colours of the sky, shade and fog, and what clouds do to them | **Sky and weather > Daylight** (the noon sky is `SkyMat`) |
| The sun and the moon | **Sky and weather > Directional Light** |
| How long a flow meter averages, and the temperatures of a heat gate | **World > Game rules > Pipes** |
| How far valve handles, needles and flaps turn | **World > Machine animations** |
| From how far you can use a whole building in operate mode, like a valve or a crank | **Construction tools** (*Inspect Distance*, also for its sign) |
| Rain, puddles and lightning | **Sky and weather > Rain** and **Lightning** |
| Bloom and colour grading | **Sky and weather > Global Volume** |
| Walking, jumping, sliding, looking and the top-down camera | **Player** |
| The camera shake close to heavy machines | **Player > Camera** |

### In the Project window

| I want to change... | Where |
|---|---|
| A building: size, ports, recipes, power, place in the menu, effects | `Assets/Prefabs/Definitions/Buildings`, one asset per building |
| What a silo, depot, sorter, incinerator, floodlight, siren, power meter or launch does: times, loads, speed, reach, pay | `Tasks`, next to `Buildings`. How much they hold is the *Capacity* of their ports, on the building. |
| The boiler of the Coal Power Plant and the blasts of the Open Pit Mine | `Tasks/CoalPowerPlant` and `Tasks/OpenPitMine`. Their manuals are in `Manuals`. |
| Lamps and sounds in a control room | **World > Operating**: *Room lights*, *Room sounds* |
| A blast: jets, dust, stones, flash, sound | **Machine effects > Blasts** |
| The crane of the Heavy Works: speeds, how far a load swings (*Most Lean*), where its posts and cabin are, what a part saves | `Tasks/HeavyWorks`. How it looks and sounds: **World > Operating > Cranes**. |
| The hot cell of the Reprocessing Plant: how far the arms go, the tray, the slots, the extra per piece, the dose | `Tasks/ReprocessingPlant`. How it looks and sounds: **World > Operating > Hot cells**. |
| Holding an arm: mouse, keys, how close you look | **World > Operating** (*Arm Grip*) |
| Sitting down: the keys, how long it takes | **World > Operating** (*Driver Seat*). Where a seat is, is on the building (*Seat*). |
| What the Sandbox Dispenser gives | Click it, or press E. How hot Hot Water and Hot Coolant come out is *Hot Temperature* on the resource, and how much one port holds is on the building. |
| The other sandbox buildings | The Trash Can has no settings. What the Power Box gives is *Kilowatts* on the building. |
| What a building or pipe costs | *Price* on its definition. Wires and data cables, the part that deleting gives back and the start amount are on **World > Game rules**, under *Money*. |
| What a part on a circuit board or control panel costs, and how much room it takes | `PartPrices.cs` |
| How much a machine pollutes or cleans | *Pollution* on its definition, in percent for as long as it works. On a resource it is what 1000 of it do in a drain or incinerator. |
| What pollution does to prices, and how fast the air changes | **World > Game rules**, under *Air*. The smog is on **Daylight**. |
| How big a circuit board is, how many gates fit on it and how fast it is | `Tasks/CircuitBoard1` to `CircuitBoard5`, next to `Buildings` |
| The plates of a control panel, and the models of the parts on it | `Tasks/PanelDesk` and so on (*Plates*, in units of 5 cm), and `PanelParts` in `Definitions` |
| What a gate does, its pins, settings and texts | `GateTypes.cs`. What can be on a control panel is in `PanelTypes.cs`. Both are one list. |
| How far a data cable reaches | **World > Game rules > Logic**. A building can have its own *Data Reach*, like the Relay. How thick they are is on **World > Models**. |
| What something sells for | *Price* on the resource. 0 = nobody takes it, less than 0 = waste that the player pays a depot for. |
| A recipe, a resource or a pipe | `Recipes`, `Resources` and `Pipes`, next to `Buildings` |
| The Nuclear Reactor: heat, rods, pumps, pressure, xenon, limits, the automatic mode, and what it burns | `Tasks > NuclearReactor`, next to `Buildings` |
| The Launch Complex: what a launch pays, the times of the count, the desks, the tanks, the wind, and how often something goes wrong | `Tasks > LaunchComplex` |
| The font of the screens on machines | `Assets/UI/Screens/PixelFont.txt`: every sign is drawn with `#` |
| Which key does what | `Assets/InputSystem/InputSystem_Actions.inputactions`. Ctrl+C, X, T, F and so on are in `HUDShortcuts.cs`. The keys written on the buttons are plain text in `GameHUD.uxml`, and hints that name a key are in the scripts of the tools, so change those too. |
| The headings in the build menu, their names and their order | `MenuSections.cs`. The groups of the recipe book are in `RecipeItemList.cs`. |
| How the HUD looks | `Assets/UI/Styles/GameHUD.uss`. What is on it is in `Assets/UI/Documents/GameHUD.uxml`. |
| The texts of the HUD | `HUDTexts.cs`, `InspectTexts.cs`, `FixtureTexts.cs`, `TaskTexts.cs` and `StatusSign.cs`. What a tool says is in the folder of that tool. |

## Adding things

**A building**

1. Put the prefab in `Assets/Prefabs/Build Prefabs`, with an empty object named `Node_Power_01`, `Node_Power_02`... at every place a wire can go. One is enough, unless it is a pole with several colours.
   For a model from the modelling script, **Tools > Import Machines** makes the prefab and the icon. It also sets the size and the ports of a definition with the same name. Importing again brings the shared materials up to date, but keeps every value that was changed in the Inspector.
2. Put its icon in `Assets/Textures/Build Icons`, with the same name as the definition you are going to make.
3. In `Assets/Prefabs/Definitions/Buildings`, choose **Create > Definitions > Build**. Fill in a unique key, the prefab, the size in cells, the ports (*Nodes*), the recipes, the power and the place in the menu. In the Factory tab every *Section* is a page, and *Tier* says under which heading a building is on it. Copying a building that looks like it (Ctrl+D) is quicker, but change the key.
4. Run **Tools > Fill Build Menu**. It adds the building to the menu and links its icon, wire points and animations. It also makes sure that small loose parts aren't drawn from far away, which saves a lot in a big factory. How small is *SmallestOnScreen* in `Assets/Editor/SmallParts.cs`. A machine with several recipes can have a clip for each: `HeavyWorks_CycleTruck` goes with the recipe `HeavyWorks_Truck`, and the other recipes show `HeavyWorks_Cycle`.
5. Set *Voltage* on the wire points of a building for high voltage. *Node* says which power node a point belongs to: 0 is red, 1 blue, and then it starts again. Points with the same number are joined inside the building, like in the Substation. A building where all points have node 0 fits every colour. *Way* is *Both* for almost everything. With *In* and *Out* the points have no colours, and the task of the building brings the power from one to the others, like in the Power Control.

**A junction:** a building with a *Lower Pipe* and an *Upper Pipe*. It has to be square with a cell in the middle, and its four ports are *Through*. The rest works by itself.

**Buttons, levers, screens and rooms:** name the parts in the model and run **Tools > Fill Build Menu**. It lists them on the prefab (*Model Parts*).

| Name | What it does |
|---|---|
| `Button_`, `Switch_`, `Lever_`, `Slider_`, `Knob_` | Can be used in operate mode |
| `Wheel_`, `Key_`, `Selector_`, `Chain_`, `Cover_`, `Plunger_` | The same, for a control room: a hand wheel you turn round, a key, a knob with fixed places, a chain you hold, a cover over something dangerous, a handle you push down |
| `Lamp_`, `Needle_`, `Spin_`, `Move_`, `Glow_` | Shows something. A `Glow_` with an `_End` is a bar that gets longer, others get brighter. |
| `Stick_` | A joystick that springs back. A `Button_` on top of it moves along (`_Forward` is fully away from the player) |
| `Hand_` | The grip of a manipulator arm. You take it, and the mouse and the keys to walk move it. |
| `Screen_` | A flat rectangle with text on it. `Screen_Main` works on every machine, and `Screen_Scale` is for the numbers and marks behind a pointer. |
| `Keypad_` | A part to type a number on |
| `Plate_01`, `Plate_02` | On a control panel: an empty object in the middle of a plate that the player puts parts on, the lowest first. Its y points up along the plate and its z out of it. |
| `Switch_Power` | Turns the machine on and off. Works on every machine. |
| `Door_` | Opens when you come close |
| `Manual_` | A manual you can pick up and read, see below |
| `Light_` | An empty object where a lamp hangs. The word after it is a kind on **Room lights**, and `Building_Word` there is only for that building. Has Shadows on a kind keeps its light inside the walls. |
| `COL_` | A box you can't walk through. With one of these the box around the whole building goes away, so you can walk in. It may be turned, and one that leans is a flight of stairs or a railing. The edge of `COL_Base` slopes, so you can walk up onto it. |
| `INSIDE_` | A box that says where indoors is. It may be turned, and slanted walls (`COL_`) cut off its corners. |

Empty objects with the same name and `_End` or `_Tip` say how a part moves: `_End` is where a button, slider or door ends up, `_Tip` and `_End` are the end of a lever or switch when it is off and on, and `_Tip` is a point in front of a knob, needle or wheel.

What they do is on the `ControlBoard` of the building, under the same name without the first word. A `BuildTask` adds its own in `AddTo`. `ReactorBoard.cs` is an example. `ControlBoard.AddScreen` puts lines, bars and a graph on a screen without any drawing code.

**A manual:** write the pages in a text file and make an asset for it with **Create > Definitions > Manual** (both in `Definitions/Manuals`). Set *Part*: `Operation` belongs to the part of the model named `Manual_Operation`. Then add it to *Manuals* on the building. The paper, the ink, the cover and the font can be different for every manual.

| In the text file | What it is |
|---|---|
| `# Starting \| Start` | A new page. *Start* is its tab, which can be left out. |
| `## Before you begin` | A smaller heading |
| `1. Switch on the pumps` | A step |
| `\| No. \| Name \|` | A row of a table. The first one is its head. |
| `![Panel]` | A picture from *Drawings*, black lines on a see-through background |
| `> Don't trust pump 3` | A note that somebody wrote by hand |
| `! Never do this` | A warning in a red frame |
| `{Pressure}` | A number of the machine, added with `ControlBoard.AddText`. Use these instead of typing numbers, so the manual is still right after balancing. `ReactorManual.cs` is an example. |

What stands before the first `#` is on the front page. A page has no scroll bar, so play the game to see if everything fits.

**Something for the interact key:** override `InteractText` and `Interact` or `HoldInteract` in the `BuildTask`. `HandCrankDefinition.cs` is the smallest example.

**A pipe fixture**, like a valve or an overflow: a building of one cell with a *Fixture*: its kind and the pipe it is part of. The ports go in this order: the way in at the left, straight on at the right, then the sides. Write in *Description* what it does. There is one asset for every pipe it fits. Put the others in *Versions* of the first one, and only that one shows in the menu: the game takes the version for the pipe under the cursor, and a placed one becomes the version of the highest tier of the pipes joined to it (`FixtureVersions`). Parts of the model named `Handle`, `Needle`, `Flap` or `Spinner` move by themselves. Parts named `Cap_01`, `Cap_02`... are the covers on the ports in the same order, and only show while nothing is joined there. For a new kind, add it to `FixtureKind` and `Fixture.Create`, and write what it does in `Simulation/Pipes/Fixtures`. Its symbol in the x-ray view is in `FixtureSymbol` in `XRayShader`, and the icon in the menu is a picture of that.

**A building that does something else than a recipe:** make a script that derives from `BuildTask` and one from `BuildTaskDefinition` in `Simulation/Tasks` (`FloodlightTask` is the shortest example), create its asset in `Tasks` and drag it to *Task* on the building. Its sentences go in `TaskTexts.cs`. If the player has to pick a resource for it, tick *Has Choice* and write a *Choice Hint*: the panel, copying and undo work by themselves, and the task reads `Build.Choice`. What only this building has to read or set goes on its control board in `AddTo`, also without a part on the model. If things can go wrong with it, give it `Alarms` and `Damage` (`ReactorAlarms.cs` is an example).

**Saves:** a new building or task is saved without any code. Never change a *Key* of something that exists, because saves use it to find it again. Saved factories are in `%USERPROFILE%\AppData\LocalLow\DefaultCompany\IndustrialistClone\Saves`.

**A building with several rooms** can get a *Room Views* component next to *Model Parts* on its prefab. Then only what is in sight from where the player stands is drawn, and lamps that reach nothing in sight are off. **Tools > Find Room Views** fills it in and takes about two minutes for the reactor. Run it again after its model, doors or lamps changed, or parts can be missing.

**Icons at the ports** need no work: the x-ray view takes them from the recipes, and from `BuildTask.GetPortResource` for buildings without one. Their size, and how long a machine with several recipes shows each one, are on *X-ray view* under *Look*.

**A recipe:** choose **Create > Definitions > Recipe** in `Recipes`, and add it to *Recipes* on the building. Inputs and outputs go to the ports of the building in the same order.

**A resource:** choose **Create > Definitions > Resource** in `Resources`. Give it a *Pipe Color* that is clearly different from the others, and a *Price* a bit above that of what it's made from.

**A kind of weather:** add its name to `WeatherKind` in `Weather.cs`, and its numbers to the *Kinds* on **World > Game rules**.

**A tool**

1. Make a script that derives from `ConstructionTool` and add it to **Construction tools**. `DeleteTool.cs` is the simplest example.
2. Add a mode to `ConstructionMode` and link it to the tool in `ConstructionTools.cs`.
3. Give it a key in `HUDShortcuts.cs`, a button in `GameHUD.uxml`, and connect both in `GameHUD.cs`.
4. Set its title, colour and hint in `StatusSign.cs`, and which button lights up in `HUDSigns.cs`.

## Words used in the code

| Word | Meaning |
|---|---|
| build | A building or machine that is placed (`Build`). What it is made from is its `BuildDefinition`. |
| task | What a building does that isn't a recipe, like storing or selling (`BuildTask`) |
| choice | The resource the player picked for a building, like what a sorter sends straight on |
| node | A place on a building where a pipe or a wire connects |
| port | A node for pipes |
| task | What a building does that isn't a recipe (`BuildTask`), like the reactor |
| control board | Everything of a building that can be read and set, and what the buttons, levers, lamps and screens on it do (`ControlBoard`) |
| signal | One thing on a control board that can be read, and often also set: on or off, how full it is, its power (`Signal`). The hand of the player and logic both use it, and the last one wins. `BuildSignals` lists what every building has. |
| gate | A bit of logic (`Gate`): it makes the numbers on its outputs from those on its inputs. Off is 0, on is 1. The same gates stand in the factory and are on circuit boards. |
| bus | One cable for 8 bits at once: a number from 0 to 255. *Bus to Bits* takes it apart, *Bits to Bus* puts it together. |
| data cable | Brings a signal from one building to another (`DataWire`). It isn't electricity. |
| design | What the player drew on a circuit board or put on a control panel (`CircuitDesign`). It is one line of text when it is copied or saved. |
| chip | A design inside another design |
| wire point | A place for the end of a wire. It belongs to a power node. |
| power node | Holds a bit of power and passes it on (`PowerNode`). A pole can have several, each with its own colour. They never mix. |
| way in, output | The power nodes of a Power Control. Wires to the first only give power, wires from the others only take it. In the x-ray view they are an arrow and the numbers 1 to 4. |
| hop | All power moves on by one building, ten times a second |
| cell | One square metre of the grid |
| junction | A building where two lines of pipe cross without joining |
| fixture | A piece of pipe that does something with what comes by, like a valve, a filter or a splitter. The line stops in it and goes on behind it, except in an open valve. |
| network | Pipes that are joined, also through junctions. Wires have no network. |

## Logic

Everything a building can tell or be told is a signal, and data cables join them. Press 6 from above, click a building, pick a signal, and do the same at the other end. When more cables end at one signal, the highest number counts. A cable reaches 25 m, and 75 m to or from a *Relay*. A signal is worked by the last one that changed it: logic or the hand of the player.

- **Gates** are single cabinets in the *Logic* tab: AND, OR, memory, delays, clocks, numbers, a bus of 8 bits, buttons, lamps and displays.
- **Circuit boards** have room for many small ones. Click one to draw on it. *Input* and *Output* in the drawing are the signals of the board in the factory. Select a few parts and make a chip of them to use them again. Buttons and switches on a board work in the drawing and when you stand in front of it.
- **Control panels** are empty desks and walls. Click one to put buttons, levers, lamps, dials, number inputs and screens on it, and then use them in operate mode. Drag the corners and sides of a part to give it another size.

Every part on a board or panel costs money, and taking it off gives a part of that back. Logic is meant to be a luxury, so the first boards come late and small drawings win.

*Save* keeps a board or panel for every factory, as a text file in `Blueprints` in the save folder. *Copy as text* puts the same text on the clipboard, to send it to somebody. The examples are in `Assets/StreamingAssets/Blueprints`. `IND-BOARD-1:` at the start is the version: a change that older games can't read needs a new number.

A new gate is one entry in `GateTypes.All` and a building with a *Gate* task. Its key can never change, because saved factories use it.

## The scripts

Every script starts with what it does and, if it's in the scene, on which object.

| Folder in `Assets/Scripts` | What is in it |
|---|---|
| `Definitions` | What a building, recipe, resource or pipe is. The assets are made from these. |
| `Simulation` | The rules, without anything to look at: machines, tasks, the reactor, pipes, power, weather, money, logic, circuit boards and control panels. Start with `World.cs`. |
| `Saving` | Saving and loading. Start with `SaveGames.cs`, and `SavedState.cs` has the rules of what is saved. |
| `WorldView` | Shows the factory: models, animations, wires, undo. Start with `WorldController.cs`. |
| `Operating` | Operate mode: buttons, levers, screens, doors and rooms. Start with `MachineOperating.cs`. |
| `Tools` | Building, wiring, piping, deleting and copying. Start with `ConstructionTools.cs`. |
| `XRay` | The see-through view of construction mode. Start with `XRayView.cs`. |
| `Effects` | Smoke, sparks, lights, sounds, dust and camera shake |
| `SkyAndWeather` | Sun, sky, rain and lightning |
| `UI` | The HUD, the build menu, the recipe book and the panels to pick a resource or the recipe of a machine. Start with `GameHUD.cs`. |
| `Player` | Walking around and both cameras |

`Assets/Editor` has the tools **Fill Build Menu** and **Import Machines**. Machines from the import share the materials in `Assets/Prefabs/Models/Materials`, so a colour or how shiny it is changes on all of them at once. A machine that went through `make.py bake` also has a `_Baked` picture (red = corners, green = grime, blue = wear, alpha = less where there is dust) and a `_Materials` file with a variant of each shared material, which only adds that picture. How strong corners, dirt and wear are in the whole game is on the object **Machine Look** in the scene, and per material under *Dirt* and *Wear*. Fire has its own shader (`Machines/Flame`) with three colours and a strength. The pipe fixtures and the coloured caps of the poles all have one material, `Assets/Prefabs/Models/Fixtures/FixtureMat`, so that each part is drawn at once. Their colours are the pixels of `FixtureColors.png` next to it (alpha is half of the smoothness), and the textures are those of the shared materials.

How it fits together: the player uses a tool, the tool asks `WorldController`, and that changes the `World`. Ten times a second the `World` moves on. Everything you see only looks at the `World` and never changes it. In operate mode `ControlHand` works the controls on the `ControlBoard` of a building directly, which can't be undone.
