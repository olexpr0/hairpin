import { dotnet } from './_framework/dotnet.js'

// One request in, one answer out. The page asks for the next steps from its own
// animation frame, so nothing runs while the game is off screen.
const INPUTS = 8
const HIDDEN = 8
const OUTPUTS = 2

function brainAt(values, from) {
  return {
    input: values.slice(from, (from += INPUTS)),
    hidden: values.slice(from, (from += HIDDEN)),
    output: values.slice(from, from + OUTPUTS),
  }
}

try {
  const runtime = await dotnet.create()
  const { Engine } = (await runtime.getAssemblyExports('Hairpin.dll')).Hairpin
  let shown = ''
  let genes = []

  const handle = {
    load: ({ points, trained }) => {
      shown = ''
      const road = Engine.Load(points, trained)
      return { road: road.length ? road : null, trained }
    },
    train: ({ steps }) => {
      const v = Engine.Train(steps)
      const [generation, alive, furthest, best, leader] = v
      // The weights only change with the car they belong to.
      if (shown !== `${generation}:${leader}`) {
        shown = `${generation}:${leader}`
        genes = Engine.Genes()
      }
      const at = 5 + INPUTS + HIDDEN + OUTPUTS
      return { generation, alive, furthest, best, leader, brain: brainAt(v, 5), genes, cars: v.slice(at) }
    },
    race: () => {
      const [best, ...genes] = Engine.StartRace()
      return { best: best ?? 0, genes }
    },
    drive: ({ steps, steer, throttle }) => {
      const v = Engine.Drive(steps, steer, throttle)
      return {
        time: v[0],
        me: { finished: v[1], x: v[3], y: v[4], heading: v[5], speed: v[6], progress: v[7], onRoad: v[8] === 1 },
        rival: { finished: v[2], x: v[9], y: v[10], heading: v[11], speed: v[12], progress: v[13] },
        brain: brainAt(v, 14),
      }
    },
  }

  self.onmessage = ({ data }) => {
    try {
      self.postMessage({ type: data.type, ...handle[data.type](data) })
    } catch (error) {
      console.error(error)
      self.postMessage({ type: 'failed' })
    }
  }
  self.postMessage({ type: 'ready' })
} catch (error) {
  console.error(error)
  self.postMessage({ type: 'failed' })
}
