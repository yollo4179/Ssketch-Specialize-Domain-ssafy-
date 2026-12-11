const fs = require('node:fs');
const path = require('node:path');
const suite = __dirname;
const labels = ['host', 'guest1', 'guest2', 'guest3'];
const trialManifest = path.join(suite, 'trials.jsonl');
function lines(file) {
  return fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '').split(/\r?\n/).filter(Boolean);
}
function utc(value) {
  const fraction = value.match(/\.(\d+)Z$/)?.[1];
  return Date.parse(value) + (fraction ? Number('0.' + fraction.slice(3)) || 0 : 0);
}
function frameStats(frames) {
  const values = frames.map(frame => frame.ms).sort((a,b)=>a-b);
  return { frames:values.length, p95:values[Math.ceil(values.length*.95)-1], p99:values[Math.ceil(values.length*.99)-1],
    cadence30:values.filter(value=>value>=28&&value<36).length, over36:values.filter(value=>value>36).length,
    over50:values.filter(value=>value>50).length, max:values.at(-1) };
}
function trace(directory,label,window) {
  const frames = [], created = new Map(), sent = new Map(), recv = new Map(), recvMonotonic = new Map(), fallback = [], lateInsert = new Set(), consumed = new Set(), extraBackfill = new Set();
  let frequency, previous, previousTick, closed = false;
  let frameBackfill = 0, maxBackfill = 0;
  for (const line of lines(path.join(directory,label+'-input-path.tsv')).slice(1)) {
    const [stage,stamp,monotonic,room,world,authority,entity,seq,ticks,result,frame,detail] = line.split('\t');
    if (stage==='clock') frequency=+result;
    if (stage==='closed') closed=result==='0';
    if (room!=='1'||world!=='2'||authority!=='2') continue;
    const time=utc(stamp), tick=+ticks;
    const inTicks=tick>=window.firstTick&&tick<window.endTick;
    if (stage==='fallback'&&inTicks) fallback.push({tick,entity,time,result,mono:+monotonic});
    if (stage==='created'&&inTicks) created.set(tick,{entity,result,time,mono:+monotonic});
    if (stage==='created'&&result==='Backfill') {
      frameBackfill++;
      if(inTicks&&frameBackfill>3) extraBackfill.add(entity+'/'+tick);
    }
    if(stage==='resolvedInput'&&result==='Received'&&inTicks) consumed.add(entity+'/'+tick);
    if (stage===(label==='host'?'hostFrame':'publishFrame')) {
      if (previous!==undefined&&time>=window.start&&time<window.end) {
        const ms=(+monotonic-previous)*1000/frequency;
        if (ms>0) frames.push({start:time-ms,end:time,ms,tick,previousTick,mono:+monotonic,previousMono:previous});
        maxBackfill=Math.max(maxBackfill,frameBackfill);
      }
      previous=+monotonic;
      previousTick=tick;
      frameBackfill=0;
    }
    if ((label!=='host'&&stage==='sent')||(label==='host'&&stage==='socketReceived')) {
      const index=label==='host'?recv:sent;
      for(const text of ticks.split(',')) {
        const number=+text;
        if(number<window.firstTick||number>=window.endTick) continue;
        const key=entity+'/'+number;
        if(!index.has(key)||index.get(key)>time) index.set(key,time);
        if(label==='host'&&(!recvMonotonic.has(key)||recvMonotonic.get(key)>+monotonic)) recvMonotonic.set(key,+monotonic);
      }
    }
    if(label==='host'&&stage==='insert'&&inTicks&&result==='RejectedStale'&&detail?.includes('firstArrival=1')) lateInsert.add(entity+'/'+tick);
  }
  if(!frequency||!closed) throw Error('Incomplete trace: '+directory+'/'+label);
  return {label,frames,created,sent,recv,recvMonotonic,fallback,lateInsert,maxBackfill,consumed,extraBackfill,entity:created.values().next().value?.entity};
}
function overlaps(reference, otherFrames) {
  const frames=otherFrames.flat().sort((a,b)=>a.start-b.start);
  let pointer=0,candidateEnd=-Infinity,count=0;
  for(const frame of reference) {
    while(pointer<frames.length&&frames[pointer].start<=frame.end-2) {
      candidateEnd=Math.max(candidateEnd,frames[pointer++].end);
    }
    if(candidateEnd>=frame.start+2)count++;
  }
  return count;
}
function hardware(directory,pids) {
  const name=path.join(directory,'hardware.csv');
  if(!fs.existsSync(name)) return {samples:0};
  const rows=lines(name).map(line=>[...line.matchAll(/"([^"]*)"/g)].map(match=>match[1]));
  const header=rows.shift();
  if(!header?.length) return {samples:0};
  const cpuIndex=header.findIndex(name=>/\\Processor\(_Total\)/i.test(name));
  const diskIndex=header.findIndex(name=>/\\PhysicalDisk\(_Total\)/i.test(name));
  const pidByColumn=header.map(name=>+name.match(/pid_(\d+)_.*engtype_3D\)/i)?.[1]);
  const columnsByAdapter=header.map((column,index)=>({index,adapter:column.match(/_(luid_0x[\da-f]+_0x[\da-f]+_phys_\d+)_eng_\d+_engtype_3D\)/i)?.[1]})).filter(item=>item.adapter);
  const mean=values=>values.length?values.reduce((a,b)=>a+b,0)/values.length:null;
  const percentile=(values,p)=>values.length?[...values].sort((a,b)=>a-b)[Math.ceil(p*values.length)-1]:null;
  const number=value=>value&&value!==' '&&Number.isFinite(+value)?+value:null;
  const valuesFor=index=> index<0?[]:rows.map(row=>number(row[index])).filter(value=>value!==null);
  const cpu=valuesFor(cpuIndex).filter(value=>value>=0&&value<=100), disk=valuesFor(diskIndex).filter(value=>value>=0);
  let invalidGpuValues=0;
  const gpu=value=>{const parsed=number(value); if(parsed===null)return null; if(parsed<0||parsed>100){invalidGpuValues++;return null;} return parsed;};
  const byClient=Object.fromEntries(Object.entries(pids).map(([label,pid])=>{
    const indices=pidByColumn.flatMap((value,index)=>value===pid?[index]:[]);
    return [label,indices.length?mean(rows.map(row=>indices.reduce((sum,index)=>sum+(gpu(row[index])??0),0))):0];
  }));
  const adapterMax=rows.flatMap(row=>{
    const totals=new Map();
    for(const {index,adapter} of columnsByAdapter) {
      const value=gpu(row[index]);
      if(value!==null)totals.set(adapter,(totals.get(adapter)??0)+value);
    }
    const valid=[...totals.values()].filter(value=>value<=105);
    return valid.length?[Math.max(...valid)]:[];
  });
  return {samples:rows.length,invalidGpuValues,cpuMean:mean(cpu),cpuP95:percentile(cpu,.95),diskMeanBytesPerSecond:mean(disk),
    busiestAdapter3dMean:mean(adapterMax),busiestAdapter3dP95:percentile(adapterMax,.95),client3dMean:byClient};
}
function summarize(trial) {
  const log=lines(path.join(trial.run,'host.log'));
  const event=which=>log.find(line=>line.includes('[test-input]')&&line.includes('event='+which));
  const start=event('start'), stop=event('stop');
  const window={firstTick:+start.match(/hostTick=(\d+)/)[1],endTick:+stop.match(/endHostTickExclusive=(\d+)/)[1],
    start:utc(start.match(/utc=(\S+)/)[1]),end:utc(stop.match(/utc=(\S+)/)[1])};
  if(window.endTick-window.firstTick!==12407||!stop.includes('complete=1'))throw Error('Incomplete F10 trace');
  const [host,...guests]=labels.map(label=>trace(trial.run,label,window));
  const byEntity=new Map(guests.map(guest=>[guest.entity,guest]));
  const slots=host.fallback.filter(row=>byEntity.has(row.entity));
  const sent=new Map(guests.flatMap(guest=>[...guest.sent]));
  const missing=slots.filter(row=>!byEntity.get(row.entity).created.has(row.tick));
  const late=slots.filter(row=>host.recvMonotonic.get(row.entity+'/'+row.tick)>row.mono);
  const requestedCap=trial.condition.endsWith('cap6')?6:3;
  const capLimitedMissing=missing.filter(row=>{
    const guest=byEntity.get(row.entity);
    const publish=guest.frames.find(frame=>frame.tick>row.tick);
    if(!publish||publish.previousTick>=row.tick)return false;
    const commands=[];
    for(let tick=publish.previousTick+1;tick<publish.tick;tick++){
      const command=guest.created.get(tick);
      if(command?.result==='Backfill'&&command.mono>publish.previousMono&&command.mono<=publish.mono)commands.push(tick);
    }
    return commands.length===requestedCap&&row.tick>commands.at(-1);
  }).length;
  const extraBackfill=guests.flatMap(guest=>[...guest.extraBackfill]);
  const extraBackfillConsumed=extraBackfill.filter(key=>host.consumed.has(key)).length;
  const socketMiss=[...sent].filter(([key,time])=>!host.recv.has(key)||host.recv.get(key)-time>5000);
  const sync={};
  for(const threshold of [36,50]){
    const hostSlow=host.frames.filter(frame=>frame.ms>threshold);
    const guestSlow=guests.map(guest=>guest.frames.filter(frame=>frame.ms>threshold));
    sync[threshold]={hostFrames:hostSlow.length,hostWithGuest:overlaps(hostSlow,guestSlow),
      guestFrames:guestSlow.flat().length,guestWithOtherGuest:guestSlow.reduce((sum,frames,index)=>sum+overlaps(frames,guestSlow.filter((_,i)=>i!==index)),0)};
  }
  const timeline=lines(path.join(trial.run,'timeline.log'));
  const pids={host:+timeline.find(line=>line.includes('event=host-start')).match(/pid=(\d+)/)[1]};
  for(let index=1;index<=3;index++) pids['guest'+index]=+timeline.find(line=>line.includes('event=guest-start index='+index+' ')).match(/pid=(\d+)/)[1];
  return {condition:trial.condition,repeat:trial.repeat,run:trial.run,slots:37221,held:slots.filter(row=>row.result==='HeldFallback').length,
    neutral:slots.filter(row=>row.result==='NeutralFallback').length,missing:missing.length,lateSocket:late.length,lateSocketHostTicks:new Set(late.map(row=>row.tick)).size,
    firstLateInsert:slots.filter(row=>host.lateInsert.has(row.entity+'/'+row.tick)).length,socketMiss:socketMiss.length,
    capLimitedMissing,extraBackfill:extraBackfill.length,extraBackfillConsumed,sync,hardware:hardware(trial.run,pids),clients:Object.fromEntries([host,...guests].map(client=>[client.label,{...frameStats(client.frames),maxBackfill:client.maxBackfill}]))};
}
function median(values) {
  const sorted=[...values].sort((a,b)=>a-b), middle=sorted.length>>>1;
  return sorted.length%2?sorted[middle]:(sorted[middle-1]+sorted[middle])/2;
}
if(!fs.existsSync(trialManifest)){console.log('No completed trials');process.exit(0);}
const manifest=lines(trialManifest).map(JSON.parse);
const completed=manifest.filter(row=>row.status==='complete');
const cachedPath=path.join(suite,'results-v3.jsonl');
const cached=new Map(!process.argv.includes('--refresh')&&fs.existsSync(cachedPath)?lines(cachedPath).map(line=>{const row=JSON.parse(line);return [row.run,row];}):[]);
const results=completed.map(trial=>cached.get(trial.run)??summarize(trial));
fs.writeFileSync(cachedPath,results.map(row=>JSON.stringify(row)).join('\n')+(results.length?'\n':''));
const groups=Object.groupBy(results,row=>row.condition);
const table=Object.fromEntries(Object.entries(groups).map(([condition,rows])=>[condition,{
  trials:rows.length,missing:rows.map(row=>row.missing),fallback:rows.map(row=>row.held+row.neutral),
  lateSocket:rows.map(row=>row.lateSocket),lateSocketHostTicks:rows.map(row=>row.lateSocketHostTicks),socketMiss:rows.map(row=>row.socketMiss),
  hostWithGuest50:rows.map(row=>row.sync[50].hostWithGuest),guestWithGuest50:rows.map(row=>row.sync[50].guestWithOtherGuest),
  guest50:rows.map(row=>row.sync[50].guestFrames),
  gpu3d:rows.map(row=>row.hardware.busiestAdapter3dP95),
  capLimitedMissing:rows.map(row=>row.capLimitedMissing),extraBackfill:rows.map(row=>row.extraBackfill),extraBackfillConsumed:rows.map(row=>row.extraBackfillConsumed),
  missingMedian:median(rows.map(row=>row.missing))
}]));
fs.writeFileSync(path.join(suite,'summary.json'),JSON.stringify({completed:results.length,failedAttempts:manifest.length-completed.length,conditions:table},null,2)+'\n');
console.log(JSON.stringify(table));


