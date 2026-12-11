const fs = require('node:fs');
const path = require('node:path');

const bounds = [14, 19, 28, 36, 50, 66.667, 100];
const names = ['<14', '14–19', '19–28', '28–36', '36–50', '50–66.7', '66.7–100', '≥100'];
function utcMilliseconds(value) {
  const fraction = value.match(/\.(\d+)Z$/)?.[1];
  return Date.parse(value) + (fraction ? Number('0.' + fraction.slice(3)) || 0 : 0);
}
function trace(directory, name) {
  const frames = [];
  const created = new Map();
  const fallbacks = [];
  let complete = false, frequency;
  for (const line of fs.readFileSync(path.join(directory, name + '-input-path.tsv'), 'utf8').split(/\r?\n/).slice(1)) {
    if (!line) continue;
    const [stage, utc, mono, room, world, epoch, entity, seq, tick, result, frame, detail] = line.split('\t');
    if (stage === 'clock') frequency = Number(result);
    if (stage === 'closed') complete = result === '0';
    if (room !== '1' || world !== '2' || epoch !== '2') continue;
    const row = { utc: utcMilliseconds(utc), mono: +mono, entity, tick: +tick, result };
    if (stage === 'created') created.set(row.tick, row);
    if (stage === 'fallback') fallbacks.push(row);
    if (stage !== (name === 'host' ? 'hostFrame' : 'publishFrame')) continue;
    const previous = frames.at(-1);
    frames.push({ ...row, previous,
      unityMs: Number(name === 'host' ? result : detail.split('=')[1]),
      realMs: previous ? (row.mono - previous.mono) * 1000 / frequency : 0 });
  }
  if (!complete || !frequency) throw Error('Incomplete clock or trace in '+directory+'/'+name);
  return { name, frames, created, fallbacks };
}
function distribution(values) {
  const counts = Object.fromEntries(names.map(name => [name, 0]));
  for (const value of values) {
    const index = bounds.findIndex(bound => value < bound);
    counts[names[index < 0 ? names.length - 1 : index]]++;
  }
  return counts;
}
function frameStats(frames, field) {
  const data = frames.map(frame => frame[field]).filter(value => Number.isFinite(value) && value > 0);
  let longestFrames = 0, currentFrames = 0, currentTime = 0, longestTimeMs = 0;
  for (const value of data) {
    if (value >= 28 && value < 36) {
      currentFrames++;
      currentTime += value;
      if (currentFrames > longestFrames) {
        longestFrames = currentFrames;
        longestTimeMs = currentTime;
      }
    } else {
      currentFrames = 0;
      currentTime = 0;
    }
  }
  return { frames: data.length, bands: distribution(data), longestFrames, longestTimeMs: +longestTimeMs.toFixed(1) };
}
function read(directory) {
  const host = trace(directory, 'host');
  const guests = [1, 2, 3].map(index => trace(directory, 'guest'+index));
  const processes = [host, ...guests];
  const log = fs.readFileSync(path.join(directory, 'host.log'), 'utf8').split(/\r?\n/);
  const start = log.find(line => line.includes('[test-input]') && line.includes('event=start'));
  const stop = log.find(line => line.includes('[test-input]') && line.includes('event=stop'));
  if (!start || !stop) throw Error('Missing F10 bounds');
  const startTick = +start.match(/hostTick=(\d+)/)[1], endTick = +stop.match(/endHostTickExclusive=(\d+)/)[1];
  const startUtc = utcMilliseconds(start.match(/utc=(\S+)/)[1]), endUtc = utcMilliseconds(stop.match(/utc=(\S+)/)[1]);
  if (endTick - startTick !== 12407 || !stop.includes('complete=1')) throw Error('Incomplete F10 window');
  const entityToGuest = new Map(guests.map(guest => [guest.created.values().next().value?.entity, guest]));
  const slots = host.fallbacks.filter(row => row.tick >= startTick && row.tick < endTick && entityToGuest.has(row.entity));
  const missing = [];
  for (const event of slots) {
    const guest = entityToGuest.get(event.entity);
    if (guest.created.has(event.tick)) continue;
    const frame = guest.frames.find(candidate => candidate.tick > event.tick);
    const bracket = frame?.previous && frame.previous.tick < event.tick ? frame : null;
    const data = { event, guest, frame: bracket };
    if (bracket) {
      const commands = [];
      for (let tick = bracket.previous.tick + 1; tick < bracket.tick; tick++) {
        const command = guest.created.get(tick);
        if (command?.result === 'Backfill' && command.mono > bracket.previous.mono && command.mono <= bracket.mono) commands.push(command);
      }
      if (commands.length === 3 && event.tick > commands.at(-1).tick) {
        data.capMs = +(event.utc - commands[0].utc).toFixed(3);
      }
    }
    missing.push(data);
  }
  const allFrameStats = guests.map(guest => {
    const frames = guest.frames.filter(frame => frame.utc >= startUtc && frame.utc < endUtc);
    const commands = [...guest.created.values()].filter(row => row.tick >= startTick && row.tick < endTick);
    return { name: guest.name, entity: guest.created.values().next().value.entity, commands: commands.length,
      backfill: commands.filter(row => row.result === 'Backfill').length, unity: frameStats(frames,'unityMs'), real: frameStats(frames,'realMs') };
  });
  const frameRanges = cutoff => processes.map(process => ({
    name: process.name,
    ranges: process.frames.filter(frame => frame.utc >= startUtc && frame.utc < endUtc && frame.realMs > cutoff)
      .map(frame => [frame.utc - startUtc - frame.realMs, frame.utc - startUtc])
  }));
  return { directory, missing, startUtc, duration: endUtc - startUtc,
    frameRanges, result: { run: path.basename(directory), fallback: slots.length, missing: missing.length, allFrameStats } };
}
function overlap(ranges, start, end) {
  if (end - start < 2) return false;
  let low = 0, high = ranges.length;
  while (low < high) {
    const middle = (low + high) >>> 1;
    if (ranges[middle][1] < start + 2) low = middle + 1;
    else high = middle;
  }
  return low < ranges.length && ranges[low][0] <= end - 2;
}
function shuffled(runs, threshold) {
  let seed = 20261210;
  function random() {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed / 4294967296;
  }
  const data = runs.map(run => ({...run, ranges: run.frameRanges(threshold)}));
  function evaluate(shift) {
    let total = 0;
    for (const run of data) {
      const offsets = run.ranges.map(() => shift ? 1000 + random() * (run.duration - 2000) : 0);
      for (const row of run.missing) {
        if (!row.frame) continue;
        const rawStart = row.frame.utc - run.startUtc - row.frame.realMs;
        const match = run.ranges.some((other,index) => {
          if (other.name === row.guest.name) return false;
          const start = (rawStart - offsets[index] + run.duration) % run.duration;
          const end = start + row.frame.realMs;
          return overlap(other.ranges, start, Math.min(end, run.duration))
            || (end > run.duration && overlap(other.ranges, 0, end - run.duration));
        });
        if (match) total++;
      }
    }
    return total;
  }
  const observed = evaluate(false);
  const simulations = Array.from({length: 1000}, () => evaluate(true)).sort((a,b) => a-b);
  return { threshold, observed, shuffledMean: simulations.reduce((a,b) => a+b,0)/simulations.length,
    shuffledP95: simulations[949], shuffledMax: simulations.at(-1) };
}
const runs = process.argv.slice(2).map(read);
for (const run of runs) console.log(JSON.stringify(run.result));
const all = runs.flatMap(run => run.missing);
const bracketed = all.filter(row => row.frame);
const caps = runs.flatMap(run => run.missing.filter(row => row.capMs !== undefined)
  .map(row=>({run:path.basename(run.directory), entity:row.event.entity, tick:row.event.tick, availableMs:row.capMs})));
console.log(JSON.stringify({missing: all.length, bracketed: bracketed.length,
  missingUnityMs: distribution(bracketed.map(row=>row.frame.unityMs)),
  missingRealMs: distribution(bracketed.map(row=>row.frame.realMs)), caps,
  shuffle: runs.length > 2 ? [33.333,36,50].map(threshold=>shuffled(runs,threshold)) : []}));
