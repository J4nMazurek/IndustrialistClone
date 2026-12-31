# IndustrialistClone

A factory-building game in Unity 6 (URP), inspired by Industrialist. Everything happens in one scene: `Assets/Scenes/GameScene.unity`.

## Where to change things

Almost everything can be changed in the Inspector. Hover over a value to see what it does. Most values also change the game while you play, but Unity forgets those changes when you stop. A value that is only read when the game starts says so in its tooltip.

### In the Hierarchy

| I want to change... | Object |
|---|---|
| Temperature, power, weather and day length: the numbers the rules use | **World > Game rules** |
| How many steps undo remembers | **World** |
| How thick wires are, and their material | **World > Models** |
| How quickly machines start, stop and glow | **World > Machine animations** |
| Smoke, steam, dust and sparks of working machines | **World > Machine effects** (the look of the particles is on *Clouds* and *Sparks*) |
| The light of fires and lamps | **World > Machine effects > Lights** |
| The drop of a building when you place it | **World > Placement effects** |
| Sounds of building, and how loud they are | **World > Placement effects > Sounds** |
| Dust when you place or delete something | **World > Placement effects > Dust** |
| The sign above machines without power | **World > No power signs** |
| How building, wiring, piping, deleting and copying feel | **Construction tools** (one component per tool, clicks and drags are on *Tool Pointer*) |
| Colours of the ghosts, the box, the ring and the preview wire | **Construction tools** (*Placement Preview*) and its children |
| The x-ray view: darkness, colours, sizes, pulses, items in the pipes | **Construction tools > X-ray view**. The legend has its own copy of the colours in `GameHUD.uss`. |
| How long notices stay, how many recipes can be pinned, the steps of the clock | **UI** |
| The FPS limits in the pause menu, and which settings a new player starts with | **UI** (*Settings*) |
| Colours of the sky, shade and fog, and what clouds do to them | **Sky and weather > Daylight** (the noon sky is `SkyMat`) |
| The sun and the moon | **Sky and weather > Directional Light** |
| How long a flow meter averages, and the temperatures of a heat gate | **World > Game rules > Pipes** |
| How far valve handles, needles and flaps turn | **World > Machine animations** |
| From how far you can turn a valve in operate mode | **Construction tools** (*Fixture Switch*) |
| Rain, puddles and lightning | **Sky and weather > Rain** and **Lightning** |
| Bloom and colour grading | **Sky and weather > Global Volume** |
| Walking, jumping, sliding, looking and the top-down camera | **Player** |
| The camera shake close to heavy machines | **Player > Camera** |

### In the Project window

| I want to change... | Where |
|---|---|
| A building: size, ports, recipes, power, place in the menu, effects | `Assets/Prefabs/Definitions/Buildings`, one asset per building |
| A recipe, a resource or a pipe | `Recipes`, `Resources` and `Pipes`, next to `Buildings` |
| Which key does what | `Assets/InputSystem/InputSystem_Actions.inputactions`. Ctrl+C, X, T, F and so on are in `HUDShortcuts.cs`. The keys written on the buttons are plain text in `GameHUD.uxml`, and hints that name a key are in the scripts of the tools, so change those too. |
| How the HUD looks | `Assets/UI/Styles/GameHUD.uss`. What is on it is in `Assets/UI/Documents/GameHUD.uxml`. |
| The texts of the HUD | `HUDTexts.cs`, `InspectTexts.cs`, `FixtureTexts.cs` and `StatusSign.cs`. What a tool says is in the folder of that tool. |

## Adding things

**A building**

1. Put the prefab in `Assets/Prefabs/Build Prefabs`, with an empty object named `Node_Power_01`, `Node_Power_02`... at every place a wire can go.
2. Put its icon in `Assets/Textures/Build Icons`, with the same name as the definition you are going to make.
3. In `Assets/Prefabs/Definitions/Buildings`, choose **Create > Definitions > Build**. Fill in a unique key, the prefab, the size in cells, the ports (*Nodes*), the recipes, the power and the place in the menu. Copying a building that looks like it (Ctrl+D) is quicker, but change the key.
4. Run **Tools > Fill Build Menu**. It adds the building to the menu and links its icon, wire points and animations.

**A junction:** a building with a *Lower Pipe* and an *Upper Pipe*. It has to be square with a cell in the middle, and its four ports are *Through*. The rest works by itself.

**A pipe fixture**, like a valve or an overflow: a building of one cell with a *Fixture*: its kind and the pipe it is part of. The ports go in this order: the way in at the left, straight on at the right, then the sides. Write in *Description* what it does. There is one asset for every pipe it fits. Put the others in *Versions* of the first one, and only that one shows in the menu: the game takes the version for the pipe under the cursor. Parts of the model named `Handle`, `Needle`, `Flap` or `Spinner` move by themselves. For a new kind, add it to `FixtureKind` and `Fixture.Create`, and write what it does in `Simulation/Pipes/Fixtures`.

**A recipe:** choose **Create > Definitions > Recipe** in `Recipes`, and add it to *Recipes* on the building. Inputs and outputs go to the ports of the building in the same order.

**A resource:** choose **Create > Definitions > Resource** in `Resources`. Give it a *Pipe Color* that is clearly different from the others.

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
| node | A place on a building where a pipe or a wire connects |
| port | A node for pipes |
| wire point | A place for the end of a wire |
| cell | One square metre of the grid |
| junction | A building where two lines of pipe cross without joining |
| fixture | A piece of pipe that does something with what comes by, like a valve, a filter or a splitter. The line stops in it and goes on behind it, except in an open valve. |
| network | Pipes that are joined, also through junctions. Wires have no network, power just follows their arrows. |

## The scripts

Every script starts with what it does and, if it's in the scene, on which object.

| Folder in `Assets/Scripts` | What is in it |
|---|---|
| `Definitions` | What a building, recipe, resource or pipe is. The assets are made from these. |
| `Simulation` | The rules, without anything to look at: machines, pipes, power, weather. Start with `World.cs`. |
| `WorldView` | Shows the factory: models, animations, wires, undo. Start with `WorldController.cs`. |
| `Tools` | Building, wiring, piping, deleting and copying. Start with `ConstructionTools.cs`. |
| `XRay` | The see-through view of construction mode. Start with `XRayView.cs`. |
| `Effects` | Smoke, sparks, lights, sounds, dust and camera shake |
| `SkyAndWeather` | Sun, sky, rain and lightning |
| `UI` | The HUD, the build menu and the recipe book. Start with `GameHUD.cs`. |
| `Player` | Walking around and both cameras |

`Assets/Editor` only has the **Fill Build Menu** tool.

How it fits together: the player uses a tool, the tool asks `WorldController`, and that changes the `World`. Ten times a second the `World` moves on. Everything you see only looks at the `World` and never changes it.
