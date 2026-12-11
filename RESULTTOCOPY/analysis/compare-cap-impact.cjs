const fs = require('node:fs');
const path = require('node:path');

const base = path.resolve('Client/Build/fallback-arrival');
const output = path.resolve('RESULTTOCOPY/cap-impact');
fs.mkdirSync(path.join(output,'raw'),{recursive:true});
const manifests = [
  {suite:path.join(base,'cap-impact-suite'),cap:3},
  {suite:path.join(base,'rendering-control-suite'),cap:6},
];
const read = file => fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'');
const lines = file => read(file).trim().split(/\r?\n/);
const percentile = (xs,p) => { const ys=[...xs].sort((a,b)=>a-b); return ys.length?ys[Math.ceil(ys.length*p)-1]:null; };
function boundaries(run) {
  const log=lines(path.join(run,'host.log'));
  const start=log.find(x=>x.includes('[test-input]')&&x.includes('event=start'));
  const stop=log.find(x=>x.includes('[test-input]')&&x.includes('event=stop'));
  const startTick=+start.match(/hostTick=(\d+)/)[1];
  const endTick=+stop.match(/endHostTickExclusive=(\d+)/)[1];
  const startUtc=Date.parse(start.match(/utc=(\S+)/)[1]);
  const endUtc=Date.parse(stop.match(/utc=(\S+)/)[1]);
  if(endTick-startTick!==12407||!stop.includes('complete=1'))throw Error(`incomplete run: ${run}`);
  return {startTick,endTick,startUtc,endUtc};
}
function summarize(trial,cap) {
  const run=trial.run, b=boundaries(run), guests=[];
  const includeRaw=trial.condition.endsWith('cap3immediate')||trial.condition.endsWith('rendered');
  const rawRun=path.join(output,'raw',`${trial.condition}-repeat${trial.repeat}`);
  if(includeRaw)fs.mkdirSync(rawRun,{recursive:true});
  const hostLines=lines(path.join(run,'host.log'));
  if(includeRaw)fs.writeFileSync(path.join(rawRun,'host-boundaries.log'),hostLines.filter(x=>x.includes('[test-input]')&&(x.includes('event=start')||x.includes('event=stop'))).join('\n')+'\n');
  for(const name of ['guest1','guest2','guest3']) {
    const traceLines=lines(path.join(run,`${name}-input-path.tsv`));
    const rows=traceLines.slice(1).map(x=>x.split('\t'));
    let hz; const creates=[], sends=[]; const firstSent=new Map(); let maxBatch=0, eightBatches=0;
    const rawInput=[traceLines[0]];
    for(let i=0;i<rows.length;i++) {
      const r=rows[i];
      if(r[0]==='clock')hz=+r[9];
      if(r[0]==='clock')rawInput.push(traceLines[i+1]);
      if(r[0]==='created'&&Date.parse(r[1])>=b.startUtc&&Date.parse(r[1])<b.endUtc){
        creates.push({tick:+r[8],row:i,utc:Date.parse(r[1]),qpc:+r[2]});
        rawInput.push(traceLines[i+1]);
      }
      if(r[0]==='sent') {
        const ticks=r[8].split(',').filter(Boolean).map(Number); maxBatch=Math.max(maxBatch,ticks.length);
        if(Date.parse(r[1])>=b.startUtc&&Date.parse(r[1])<b.endUtc){
          if(ticks.length===8)eightBatches++;
          rawInput.push(traceLines[i+1]);
        }
        sends.push({row:i,utc:Date.parse(r[1]),qpc:+r[2],ticks});
        for(const tick of ticks)if(!firstSent.has(tick))firstSent.set(tick,{utc:Date.parse(r[1]),qpc:+r[2]});
      }
    }
    if(!hz)throw Error(`missing trace clock: ${run}/${name}`);
    let capLimited=0,deferredInitial=0,unreceivedFirstSend=0; const delayMs=[];
    for(const c of creates) {
      const firstBatch=sends.find(s=>s.row>c.row);
      const final=firstSent.get(c.tick);
      if(!final){unreceivedFirstSend++;continue;}
      delayMs.push((final.qpc-c.qpc)*1000/hz);
      if(firstBatch&&!firstBatch.ticks.includes(c.tick)) {
        deferredInitial++;
        if(firstBatch.ticks.length===8&&c.tick<Math.min(...firstBatch.ticks))capLimited++;
      }
    }
    const log=lines(path.join(run,`${name}.log`));
    const distances=[],smoothDistances=[],snapDistances=[]; let smooth=0,snap=0;
    const rawReconciles=[],session=[];
    for(const l of log) {
      if(l.includes('[frame-runtime]')||(l.includes('[test-input]')&&(l.includes('event=start')||l.includes('event=stop'))))session.push(l);
      if(!l.includes('[rubber-banding][guest-reconcile]')||!l.includes('world=2'))continue;
      const tick=+(l.match(/hostTick=(\d+)/)||[])[1];
      if(!(tick>=b.startTick&&tick<b.endTick))continue;
      rawReconciles.push(l);
      const d=+(l.match(/distance=([0-9.]+)/)||[])[1];
      if(!Number.isFinite(d))continue;
      distances.push(d);
      if(l.includes('mode=smooth')){smooth++;smoothDistances.push(d);} else {snap++;snapDistances.push(d);}
    }
    if(includeRaw){
      fs.writeFileSync(path.join(rawRun,`${name}-input-events.tsv`),rawInput.join('\n')+'\n');
      fs.writeFileSync(path.join(rawRun,`${name}-reconcile.log`),rawReconciles.join('\n')+(rawReconciles.length?'\n':''));
      fs.writeFileSync(path.join(rawRun,`${name}-session.log`),session.join('\n')+'\n');
    }
    guests.push({guest:name,created:creates.length,firstSentObserved:delayMs.length,
      firstSendMissing:unreceivedFirstSend,initialBatchDeferred:deferredInitial,cap8FirstSendDeferred:capLimited,
      firstSendDelayMs:{p50:percentile(delayMs,.5),p95:percentile(delayMs,.95),max:delayMs.length?Math.max(...delayMs):null},
      maxBatchSize:maxBatch,eightCommandBatches:eightBatches,
      loggedReconcilesOver2cm:distances.length,loggedSmoothOver2cm:smooth,loggedSnapOrTeleport:snap,
      correctionDistanceM:{p50:percentile(distances,.5),p95:percentile(distances,.95),max:distances.length?Math.max(...distances):null},
      smoothCorrectionDistancesM:smoothDistances,snapCorrectionDistancesM:snapDistances,
      firstSendDelaysMs:delayMs});
  }
  return {condition:trial.condition,repeat:trial.repeat,cap,run,guests};
}
const trials=[];
for(const {suite,cap} of manifests) {
  for(const raw of lines(path.join(suite,'trials.jsonl'))) {
    const t=JSON.parse(raw); if(t.status==='complete')trials.push(summarize(t,cap));
  }
}
const selected=trials.filter(x=>x.condition.endsWith('cap3immediate')||x.condition.endsWith('rendered'));
const auditRuns=selected.map(r=>({...r,guests:r.guests.map(g=>{
  const {smoothCorrectionDistancesM,snapCorrectionDistancesM,firstSendDelaysMs,...compact}=g;
  return compact;
})}));
fs.writeFileSync(path.join(output,'runs.json'),JSON.stringify(auditRuns,null,2)+'\n');
const groups={};
for(const t of selected) {
  const key=`lead${t.condition.match(/lead(\d)/)[1]}-cap${t.cap}`;
  (groups[key]??=[]).push(t);
}
const summary={};
for(const [key,rs] of Object.entries(groups)) {
  const gs=rs.flatMap(r=>r.guests);
  const total=field=>gs.reduce((n,x)=>n+x[field],0);
  const smoothDistances=gs.flatMap(x=>x.smoothCorrectionDistancesM);
  const snapDistances=gs.flatMap(x=>x.snapCorrectionDistancesM);
  const allSendDelays=gs.flatMap(x=>x.firstSendDelaysMs);
  const distStats=xs=>({n:xs.length,p50:percentile(xs,.5),p95:percentile(xs,.95),max:xs.length?Math.max(...xs):null});
  summary[key]={runs:rs.length,guestRuns:gs.length,created:total('created'),firstSendMissing:total('firstSendMissing'),
    cap8FirstSendDeferred:total('cap8FirstSendDeferred'),initialBatchDeferred:total('initialBatchDeferred'),
    eightCommandBatches:total('eightCommandBatches'),firstSendDelayMs:distStats(allSendDelays),
    loggedReconcilesOver2cm:total('loggedReconcilesOver2cm'),loggedSmoothOver2cm:total('loggedSmoothOver2cm'),
    loggedSnapOrTeleport:total('loggedSnapOrTeleport'),smoothCorrectionDistanceM:distStats(smoothDistances),
    snapCorrectionDistanceM:distStats(snapDistances),perRun:rs.map(r=>({repeat:r.repeat,guests:r.guests.map(g=>({guest:g.guest,created:g.created,
      cap8FirstSendDeferred:g.cap8FirstSendDeferred,initialBatchDeferred:g.initialBatchDeferred,
      firstSendDelayMs:g.firstSendDelayMs,loggedReconcilesOver2cm:g.loggedReconcilesOver2cm,
      correctionDistanceM:g.correctionDistanceM,smoothCorrectionDistanceM:distStats(g.smoothCorrectionDistancesM),
      loggedSmoothOver2cm:g.loggedSmoothOver2cm,loggedSnapOrTeleport:g.loggedSnapOrTeleport}))}))};
}
fs.writeFileSync(path.join(output,'summary.json'),JSON.stringify(summary,null,2)+'\n');
console.log(JSON.stringify(summary,null,2));
