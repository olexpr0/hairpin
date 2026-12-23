<h1 align="center">Hairpin</h1>

<p align="center">Draw a track. Watch small neural networks learn to drive it. Then race one.</p>

<p align="center">
  <a href="https://github.com/olexpr0/hairpin/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/olexpr0/hairpin/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-blue.svg"></a>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512bd4.svg">
</p>

<p align="center"><img src="docs/learning.gif" width="720" alt="48 cars crash at the first corner, get further with each generation, and by generation 38 finish the race"></p>

Hairpin is a neuroevolution engine and a racing game in plain C#, with no NuGet packages. It runs in any .NET 10 program, and in the browser as WebAssembly inside a web worker.

- **Any track.** A hand-drawn loop becomes a smooth road, or is refused if no road fits.
- **Learning from nothing.** 48 random networks drive, the best ones have children, and the median random track is solved in 5 generations. There are no gradients and no recorded laps.
- **A trained network included.** It drives about 19 in 20 tracks it has never seen, at the first attempt.
- **Small enough to read.** The engine is seven short files, and a whole brain is 90 numbers.

## Contents

- [Quick start](#quick-start)
- [How it works](#how-it-works)
- [Use it in your project](#use-it-in-your-project)
- [Worker API](#worker-api)
- [Adapt it](#adapt-it)
- [Development](#development)
- [Contributing](#contributing)
- [License](#license)

## Quick start

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
git clone https://github.com/olexpr0/hairpin.git
cd hairpin
dotnet run --project Browser -c Release
```

Open the `App url` it prints. Race with the arrow keys, draw a loop on the canvas for a new track, or press **Learn from nothing** to see what the animation above shows.

## How it works

```mermaid
flowchart LR
  Drawing --> Track
  Track -- "7 distances" --> Network
  Car -- speed --> Network
  Network -- "steering, throttle" --> Car
  Car -- "distance, time" --> Evolution
  Evolution -- "new weights" --> Network
```

| File | What it does |
| --- | --- |
| [`Track.cs`](src/Track.cs) | Resamples and smooths a drawing until a car can take every corner. A precomputed grid of distances to the kerb keeps the sensors cheap. |
| [`Car.cs`](src/Car.cs) | Arcade physics at 60 steps a second. Grip limits how hard you can turn at speed, so a hairpin has to be braked for. |
| [`Network.cs`](src/Network.cs) | A feed-forward network with one hidden layer and `tanh`. All weights and biases sit in one flat array. |
| [`Driver.cs`](src/Driver.cs) | Connects a network to a car: seven distances and the speed in, steering and throttle out. |
| [`Evolution.cs`](src/Evolution.cs) | The learning. Whoever gets furthest, then whoever finishes two laps fastest, becomes a parent of the next generation, with crossover and mutation. |
| [`Trained.cs`](src/Trained.cs) | The weights of a network bred on random tracks by [`Trainer`](Trainer/Program.cs). |
| [`Race.cs`](src/Race.cs) | A person against a network, over the same distance with the same physics. |

The simulation has no randomness of its own. The same weights on the same track always drive the same race, so a rival that has finished once will finish again.

## Use it in your project

### In C#

There is no NuGet package. Clone the repository next to your project and compile the sources in:

```xml
<ItemGroup>
  <Compile Include="../hairpin/src/*.cs" />
</ItemGroup>
```

```csharp
using Hairpin;

// x,y pairs inside a world of 1000 x 560.
double[] drawing = [120, 300, 300, 80, 700, 80, 880, 300, 700, 480, 300, 480];
var track = Track.FromDrawing(drawing) ?? throw new Exception("No road fits");

// Learn this track from nothing.
var evolution = new Evolution(track, new Random(1));
while (evolution.Champion is null) evolution.Step();
Console.WriteLine($"Generation {evolution.Generation}: {evolution.ChampionSteps / (double)Car.Hz:0.0} s");

// Or let the trained network drive it at sight.
var (steps, progress) = Evolution.Solo(track, Trained.Genes);
```

That loop has no limit. Stop it after some number of generations if the track may be too hard.

`Network` knows nothing about cars, so you can also use it alone:

```csharp
var brain = new Network(inputs: 3, hidden: 4, outputs: 1, genes); // Network.GeneCount(3, 4, 1) numbers
brain.Input[0] = 0.5;
brain.Forward();
Console.WriteLine(brain.Output[0]);
```

### On a website

The browser build is static files, so it works with any framework and any host. This script runs the checks, builds, and copies the engine with the .NET licences it needs (PowerShell 7, on any system):

```sh
pwsh ./publish.ps1 ../my-site/public/hairpin
```

```js
const engine = new Worker('/hairpin/worker.js', { type: 'module' })

engine.onmessage = ({ data }) => {
  if (data.type === 'ready') engine.postMessage({ type: 'load', points, trained: true })
  if (data.type === 'load' && data.road) engine.postMessage({ type: 'race' })
  // ...
}
```

[`Browser/wwwroot/index.html`](Browser/wwwroot/index.html) is a complete game on top of the worker, with no dependencies. Start from it.

The build is about 4.5 MB before compression. If your site sends a Content Security Policy, the worker needs `'wasm-unsafe-eval'` in `script-src`.

## Worker API

Send a message, get one answer with the same `type`. The worker never runs on its own: it advances only by the `steps` you ask for, so a hidden page costs nothing. It sends `ready` once at the start, and `failed` if something goes wrong (details go to the console).

| Send | Answer |
| --- | --- |
| `{ type: 'load', points, trained }` | `road`: the centreline as flat x,y pairs, or `null` if no road fits. `trained`: what you sent. |
| `{ type: 'train', steps }` | `generation`, `alive`, `furthest` (0..1), `best` (seconds, 0 until a car finishes), `leader`, `brain`, `genes`, `cars` |
| `{ type: 'race' }` | `best`: the rival's time in seconds, or 0 if no network can finish yet, so train first. `genes`: the rival's weights. |
| `{ type: 'drive', steps, steer, throttle }` | `time`, `me`, `rival`, `brain`. Each car has `x`, `y`, `heading`, `speed`, `progress` (0..1) and `finished` (seconds, 0 while driving). `me` also has `onRoad`. |

- `points` are flat x,y pairs in a world of 1000 × 560. The road is 64 wide.
- `trained: true` starts from the trained network, `false` from random ones.
- `steer` and `throttle` go from -1 to 1. Negative throttle brakes. There are 60 steps in a second.
- `cars` holds four numbers for each of the 48 cars: x, y, heading, and 1 while it is still driving.
- `brain` holds the current `input`, `hidden` and `output` values of the leader or the rival, ready to draw.

## Adapt it

| To change | Edit |
| --- | --- |
| How the car feels | The constants at the top of `Car.cs` |
| World size, road width, tightest corner | The constants at the top of `Track.cs` |
| What the network sees | `Sensors` and `Inputs` in `Driver.cs`, and `INPUTS` in `worker.js` |
| The size of the network | `Hidden` in `Driver.cs`, and `HIDDEN` in `worker.js` |
| What counts as good driving | `fitness` in `Evolution.Step` |
| How fast it learns | `Population`, `Parents`, `Elites` and `jump` in `Evolution.cs` |

Any change to the car, the sensors or the network makes `Trained.cs` out of date. Breed a new one and paste the printed numbers into that file:

```sh
dotnet run --project Trainer -c Release         # 45 seconds of training
dotnet run --project Trainer -c Release -- 300  # or as many seconds as you like
```

To teach something other than driving, keep `Network.cs`, replace `Driver` with your own inputs and outputs, and give `Evolution` a new `fitness`. `Evolution` is written for tracks, so expect to edit it rather than configure it.

## Development

```sh
dotnet run --project Tests -c Release      # all checks, under a minute
dotnet run --project Browser -c Release    # the demo
```

The checks are a plain console program. They compare the network with a hand-computed case, learn four tracks from eight random seeds each, replay every winner, and send the trained network over 400 tracks it has not seen.

```
src/       the engine
Browser/   the WebAssembly build, its worker and the demo page
Trainer/   breeds the network in src/Trained.cs
Tests/     the checks, and the random track generator
```

## Contributing

Issues and pull requests are welcome. For anything larger than a fix, open an issue first. Before you send a pull request, run the checks, and please keep the engine free of dependencies.

## License

[MIT](LICENSE). Browser builds also contain the .NET runtime, which has its own licence; `publish.ps1` copies its notices next to the build.
