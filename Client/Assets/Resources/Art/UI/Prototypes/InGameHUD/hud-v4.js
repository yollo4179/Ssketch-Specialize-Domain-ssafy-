'use strict';
const $=id=>document.getElementById(id);
const icon=name=>'<svg aria-hidden="true"><use href="#i-'+name+'"/></svg>';
// Demo data adapters. Replace with CanvasPainter / DrawingConfig / SettingsService at Unity integration.
const bindings={brush:'B',eraser:'X',finish:'F',interact:'E'};
const palette=[['검정','#1f1c21',35,37],['빨강','#d12e29',18,100],['주황','#f28c2e',40,166],['노랑','#f2d147',110,208],['초록','#5c9952',188,186],['파랑','#4d80d9',226,118],['보라','#8c59b3',156,87],['흰색','#fafaf5',96,98]];
const brushes=[['일반 붓','brush','부드럽게 이어 그리기'],['스프레이','spray','작은 물감 입자를 뿌려요'],['스테디 펜','pen','흔들림을 줄여 선을 그려요']];
const sceneNames={explore:'낮 · 탐색',draw:'그리기',ready:'준비 완료',night:'밤 · 탐색',carry:'그림 운반',qte:'잠금 해제',morning:'아침 · 탐색',review:'평가 입력',result:'평가 결과',duel:'결투'};
const state={scene:'draw',color:0,brush:0,eraser:false,width:.030,strokes:[],active:null,reviewed:0,score:5,comment:'',qteIndex:0,qteStage:1,failures:0,qteRemaining:1,qteLast:0,cooldown:0,toastTimers:[],warning:false};
Object.assign(state,{slot:0,reviews:[null,null,null,null],aiming:false,weapon:'gun',ammo:6,reload:0});
const canvas=$('painting'),ctx=canvas.getContext('2d');
const sample=document.createElement('canvas');sample.width=960;sample.height=640;
function drawSample(){
  const c=sample.getContext('2d');c.clearRect(0,0,960,640);c.fillStyle='#f5edda';c.fillRect(0,0,960,640);
  c.lineCap='round';c.lineJoin='round';
  function path(points,color,width=8,fill=false){c.beginPath();points.forEach((p,i)=>i?c.lineTo(...p):c.moveTo(...p));c.strokeStyle=color;c.lineWidth=width;if(fill){c.closePath();c.fillStyle=fill;c.fill()}c.stroke()}
  c.fillStyle='#f0cc66';c.beginPath();c.arc(700,141,73,0,Math.PI*2);c.fill();c.fillStyle='#f5edda';c.beginPath();c.arc(728,112,68,0,Math.PI*2);c.fill();
  for(const [x,y] of [[125,120],[420,105],[800,295],[560,155],[211,242]]){path([[x-10,y],[x+10,y]],'#ba9861',4);path([[x,y-11],[x,y+11]],'#ba9861',4)}
  path([[159,490],[228,477],[320,492],[429,481],[522,495],[619,476],[771,483]],'#85985b',5);
  path([[371,265],[568,323],[514,409],[337,368]],'#89612f',7,'#eab748');
  path([[371,265],[352,350],[337,368]],'#89612f',5);path([[352,350],[514,409]],'#a57639',5);
  c.fillStyle='#be8933';for(const [x,y,r] of [[409,316,10],[491,336,13],[436,356,7],[372,362,6]]){c.beginPath();c.ellipse(x,y,r,r*.8,-.2,0,Math.PI*2);c.fill()}
  path([[395,392],[371,439],[336,433]],'#59462e',8);path([[477,410],[501,438],[534,419]],'#59462e',8);
  path([[537,345],[581,369],[608,347]],'#59462e',7);path([[348,310],[305,329],[286,308]],'#59462e',7);
  c.fillStyle='#4b3b27';c.beginPath();c.arc(473,307,5,0,Math.PI*2);c.fill();
  path([[247,377],[295,377]],'#b79965',5);path([[223,403],[294,403]],'#b79965',5);
}
drawSample();
function drawStroke(c,s){
  c.strokeStyle=s.eraser?'#f5edda':s.color;c.fillStyle=c.strokeStyle;c.lineWidth=s.width*640*(s.eraser?2:1);c.lineCap='round';c.lineJoin='round';
  if(s.brush===1&&!s.eraser){for(let i=0;i<s.points.length;i++){const p=s.points[i];for(let j=0;j<8;j++){const a=(i*17+j*43)*2.399,r=(j+1)/8*c.lineWidth*.8;c.beginPath();c.arc(p.x+Math.cos(a)*r,p.y+Math.sin(a)*r,Math.max(1,c.lineWidth*.085),0,Math.PI*2);c.fill()}}}
  else{c.beginPath();s.points.forEach((p,i)=>i?c.lineTo(p.x,p.y):c.moveTo(p.x,p.y));if(s.points.length===1)c.lineTo(s.points[0].x+.1,s.points[0].y);c.stroke()}
}
function repaint(){ctx.drawImage(sample,0,0);state.strokes.forEach(s=>drawStroke(ctx,s));if(state.active)drawStroke(ctx,state.active);$('undo').disabled=!state.strokes.length;updateReviewImage()}
function updateReviewImage(){$('review-painting').getContext('2d').drawImage(canvas,0,0)}
function updateTool(){
  document.querySelectorAll('.swatch').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===state.color)));
  document.querySelectorAll('.tool-choice').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===state.brush&&!state.eraser)));
  $('color-name').textContent=palette[state.color][0]+' · '+(state.color+1);
  $('tool-name').textContent=state.eraser?'지우개':brushes[state.brush][0];
  $('tool-description').textContent=state.eraser?'내 그림을 지우고 다시 그려요':brushes[state.brush][2];
  $('eraser').classList.toggle('active',state.eraser);$('eraser').setAttribute('aria-pressed',String(state.eraser));$('eraser').querySelector('i').textContent=state.eraser?'ON':'OFF';
  $('width').value=Math.round(state.width*1000);$('width-value').textContent=Math.round((state.width-.008)/.112*100)+'%';
  $('stroke-sample').style.setProperty('--stroke',Math.max(3,state.width*180)+'px');$('stroke-sample').style.setProperty('--paint',state.eraser?'#d8caa9':palette[state.color][1]);
}
palette.forEach(([name,color,x,y],i)=>{const b=document.createElement('button');b.className='swatch';b.style.cssText='--x:'+x+'px;--y:'+y+'px;--color:'+color;b.setAttribute('aria-label',(i+1)+'번 '+name);b.innerHTML='<kbd>'+(i+1)+'</kbd>';b.onclick=()=>{state.color=i;updateTool()};$('palette').append(b)});
brushes.forEach(([name,id],i)=>{const b=document.createElement('button');b.className='tool-choice';b.setAttribute('aria-label',name);b.innerHTML=icon(id);b.onclick=()=>{state.brush=i;state.eraser=false;updateTool()};$('tool-buttons').append(b)});
document.querySelectorAll('[data-binding]').forEach(k=>k.textContent=bindings[k.dataset.binding]);
$('eraser').onclick=()=>{state.eraser=!state.eraser;updateTool()};
$('width').oninput=e=>{state.width=Number(e.target.value)/1000;updateTool()};
$('undo').onclick=()=>{if(state.strokes.length){state.strokes.pop();repaint();$('drawing-status').textContent='마지막 한 획을 되돌렸어요'}};
function canvasPoint(e){const r=canvas.getBoundingClientRect();return{x:(e.clientX-r.left)/r.width*960,y:(e.clientY-r.top)/r.height*640}}
canvas.addEventListener('pointerdown',e=>{if(state.scene!=='draw'||e.button!==0)return;canvas.setPointerCapture(e.pointerId);state.active={color:palette[state.color][1],brush:state.brush,width:state.width,eraser:state.eraser,points:[canvasPoint(e)]};repaint()});
canvas.addEventListener('pointermove',e=>{
 const r=canvas.parentElement.getBoundingClientRect(),cr=canvas.getBoundingClientRect(),c=$('brush-cursor');
 c.style.display=e.clientX>=cr.left&&e.clientX<=cr.right&&e.clientY>=cr.top&&e.clientY<=cr.bottom?'block':'none';
 c.style.left=(e.clientX-r.left)/(r.width/canvas.parentElement.offsetWidth)+'px';c.style.top=(e.clientY-r.top)/(r.height/canvas.parentElement.offsetHeight)+'px';
 const w=state.width*canvas.clientHeight*(state.eraser?2:1);c.style.width=c.style.height=w+'px';
 if(!state.active)return;let p=canvasPoint(e);if(state.active.brush===2){const old=state.active.points.at(-1);p={x:old.x+(p.x-old.x)*.35,y:old.y+(p.y-old.y)*.35}}
 state.active.points.push(p);repaint()
});
function commitStroke(){if(state.active){state.strokes.push(state.active);state.active=null;repaint();$('drawing-status').textContent='한 획을 더했어요 · 다음 선도 이어 그려요'}}
canvas.addEventListener('pointerup',commitStroke);canvas.addEventListener('pointercancel',commitStroke);canvas.addEventListener('pointerleave',()=>$('brush-cursor').style.display='none');
function onWheel(e){if(state.scene!=='draw')return;e.preventDefault();state.width=Math.max(.008,Math.min(.120,state.width+(e.deltaY<0?.004:-.004)));updateTool()}
canvas.addEventListener('wheel',onWheel,{passive:false});$('paint-kit').addEventListener('wheel',onWheel,{passive:false});
const scenes=Object.keys(sceneNames);
const previewToggle=document.createElement('button');previewToggle.id='toggle-preview';previewToggle.textContent='시안 조작 · 10개 상태 펼치기';previewToggle.setAttribute('aria-expanded','false');document.querySelector('.preview-controls').prepend(previewToggle);
previewToggle.onclick=()=>{const open=document.querySelector('.preview-controls').classList.toggle('open');previewToggle.setAttribute('aria-expanded',String(open));previewToggle.textContent=open?'조작판 접기':'시안 조작 · 10개 상태 펼치기'};
scenes.forEach(name=>{const b=document.createElement('button');b.textContent=sceneNames[name];b.dataset.scene=name;b.onclick=()=>setScene(name);$('scene-buttons').append(b)});
function show(id,visible){$(id).hidden=!visible}
function clearToasts(){state.toastTimers.forEach(clearTimeout);state.toastTimers=[];$('toasts').replaceChildren()}
function toast(text,alarm=false,sub='',count=1,hold=false){
 const duplicate=[...$('toasts').children].find(n=>n.dataset.message===text);
 if(duplicate){let n=duplicate.querySelector('b');if(!n){n=document.createElement('b');duplicate.append(n)}duplicate.dataset.count=Number(duplicate.dataset.count)+count;n.textContent='×'+duplicate.dataset.count;return}
 const node=document.createElement('div');node.className='toast'+(alarm?' alarm':'');node.innerHTML=icon(alarm?'bell':'check');
 node.dataset.message=text;node.dataset.count=count;
 const content=document.createElement('div'),heading=document.createElement('strong');heading.textContent=text;content.append(heading);
 if(sub){const detail=document.createElement('span');detail.textContent=sub;content.append(detail)}node.append(content);
 if(count>1){const n=document.createElement('b');n.textContent='×'+count;node.append(n)}$('toasts').append(node);
 const visibleLimit=['draw','review'].includes(state.scene)?1:3;
 while($('toasts').children.length>visibleLimit)$('toasts').firstElementChild.remove();
 if(!hold)state.toastTimers.push(setTimeout(()=>node.remove(),3500));
}
function updateProgress(){
 const morning=['morning','review'].includes(state.scene),ready=state.scene==='ready',count=morning?state.reviewed:ready?3:2;
 $('progress-label').textContent=morning?'평가 진행':'그림 준비';
 $('progress-detail').textContent=morning?'평가 '+count+' / 4 · 기둥에서 그림 선택':'완료 '+count+' / 4 · '+(ready?'내 그림 준비 완료':'내 그림은 그리는 중');
 $('progress-tokens').innerHTML=Array.from({length:4},(_,i)=>'<span class="token '+((morning?state.reviews[i]:i>0&&i<=2||ready&&i===0)?'done ':'')+(!morning&&i===0?'self':'')+'">'+(morning?String(i+1):i===0?'나':String(i+1))+'</span>').join('');
}
function setScene(scene){
 document.querySelector('.preview-controls').classList.remove('open');previewToggle.setAttribute('aria-expanded','false');previewToggle.textContent='시안 조작 · 10개 상태 펼치기';
 if(!scenes.includes(scene))scene='draw';commitStroke();state.scene=scene;clearToasts();state.warning=false;$('time').parentElement.classList.remove('urgent');$('brush-cursor').style.display='none';
 const night=['night','carry','qte'].includes(scene),morning=['morning','review','result'].includes(scene),cinema=['result','duel'].includes(scene);
 $('stage').dataset.scene=scene;$('stage').dataset.phase=night?'night':morning?'morning':'day';
 $('phase-name').textContent=night?'밤 · 그림을 지켜요':morning?'아침 · 그림을 만나요':'낮 · 그림을 그려요';
 $('time').textContent=night?'0:38':morning?'0:42':'1:54';
 $('stage').querySelector('.phase-icon use').setAttribute('href',night?'#i-moon':'#i-sun');
 $('stage').querySelector('.top-stack').hidden=cinema;
 $('stage').querySelector('.progress-panel').hidden=night||cinema;
 $('stage').querySelector('.self-tag').hidden=cinema;
 $('self-label').textContent=night?'익명의 밤':morning?'마을 전시회':'내 작업실';
 $('self-detail').textContent=night?'누가 그렸는지, 누가 왔는지 비밀':morning?'그림만 보고 점수를 매겨요':'직접 그린 한 점이 오늘의 시작';
 ['paint-kit','drawing-area','drawing-note'].forEach(id=>show(id,scene==='draw'));
 show('qte',scene==='qte');show('ready-card',scene==='ready');show('review-card',scene==='review');show('cinematic',cinema);
 const exploring=['explore','night','carry','morning'].includes(scene);
 show('objective',exploring||scene==='ready');show('interaction',exploring);show('equipment',night||scene==='duel');updateEquipment();
 $('objective-title').textContent=night?'내 그림을 지키고, 다른 그림을 노려요':morning?'마을 가운데 전시 기둥으로':scene==='ready'?'친구들의 준비를 기다려요':'내 이젤로 가세요';
 $('objective-detail').textContent=night?'잠긴 문 앞에서 장치를 해제할 수 있어요.':morning?'그림에 다가가 점수와 한 줄 감상을 남겨요.':scene==='ready'?'모두 준비되면 다음 페이즈가 시작돼요.':'이젤 앞에서 그리기를 시작할 수 있어요.';
 $('interaction').querySelector('span').textContent=scene==='carry'?'그림 놓기 · R 던지기':night?'자물쇠 · 해제하기':morning?'그림 '+(state.slot+1)+' · 평가하기':'내 이젤 · 그림 그리기';
 $('interaction').querySelector('kbd').textContent=scene==='explore'?bindings.finish:bindings.interact;
 if(scene==='carry'){$('objective-title').textContent='그림을 들고 있어요';$('objective-detail').textContent='그림을 운반하는 동안 장비를 사용할 수 없어요.'}
 updateProgress();document.querySelectorAll('[data-scene]').forEach(b=>{if(b.tagName==='BUTTON')b.classList.toggle('active',b.dataset.scene===scene)});
 if(scene==='qte'){state.qteIndex=0;state.qteStage=1;state.failures=0;state.qteRemaining=1;state.qteLast=performance.now();renderQte()}
 if(scene==='review'){const saved=state.reviews[state.slot];$('score').value=saved?saved.score:5;$('score-output').textContent=$('score').value;$('comment').value=saved?saved.comment:'';$('review-number').textContent=state.slot+1;document.querySelector('.review-art span').textContent=$('topic').textContent;updateComment();$('submit-review').textContent=saved?'평가 수정':'평가 등록';updateReviewImage()}
 if(cinema){$('cinema-eyebrow').textContent=scene==='duel'?'마지막 승부':'아침의 전시 결과';$('cinema-title').textContent=scene==='duel'?'동점 · 결투':'세 번째 그림 이야기';$('cinema-main').textContent=scene==='duel'?'남은 참가자 2 / 2':'그림 1 · 평균 8.0점';$('cinema-sub').textContent=scene==='duel'?'끝까지 경기장에 남아보세요':'현재 소유자의 점수에 반영됩니다'}
 $('preview-note').textContent=night?'밤은 낮 캡처에 색조를 적용한 시각 시뮬레이션 · 실제 Unity 야간 조명 검증 전':'HTML 조작 시뮬레이션 · Unity 데이터 연결 전';
}
const qteKeys=['W','A','S','D','W','D'];
function renderQte(){
 $('qte-step').textContent=state.qteStage+' / 2';$('qte-stage').textContent=state.qteStage+' / 2단계';
 $('qte-hint').textContent=state.failures?'실패 '+state.failures+'회 · 처음부터 다시 눌러요':'빛나는 키부터 순서대로 눌러주세요';
 $('qte-keys').innerHTML=qteKeys.map((k,i)=>'<span class="qte-key '+(i<state.qteIndex?'done':i===state.qteIndex?'next':'')+'">'+(i<state.qteIndex?'✓':k)+'</span>').join('');
}
function failQte(){state.failures++;state.qteIndex=0;state.qteRemaining=1;$('qte').classList.remove('failed');void $('qte').offsetWidth;$('qte').classList.add('failed');renderQte()}
function inputQte(key){
 if(key!==qteKeys[state.qteIndex]){failQte();return}
 state.qteIndex++;if(state.qteIndex===qteKeys.length){if(state.qteStage===1){state.qteStage=2;state.qteIndex=0;state.qteRemaining=1}else{setScene('night');toast('자물쇠를 해제했어요',false,'이제 문 안으로 들어갈 수 있어요');return}}renderQte()
}
$('interaction').onclick=()=>setScene(state.scene==='carry'?'night':state.scene==='night'?'qte':state.scene==='morning'?'review':'draw');
$('finish').onclick=()=>{setScene('ready');toast('내 그림 준비 완료',false,'다른 친구들의 준비를 기다려요')};
$('return-draw').onclick=()=>setScene('draw');$('cancel-qte').onclick=()=>{setScene('night');toast('해제를 그만두었어요')};
$('close-review').onclick=()=>setScene('morning');
$('score').oninput=e=>$('score-output').textContent=e.target.value;
function updateComment(){$('comment-count').textContent=$('comment').value.length+' / 100'}
$('comment').oninput=updateComment;
$('submit-review').onclick=()=>{state.score=Number($('score').value);state.comment=$('comment').value;state.reviews[state.slot]={score:state.score,comment:state.comment};state.reviewed=state.reviews.filter(Boolean).length;setScene('morning');toast(state.reviewed===4?'모든 그림의 평가를 마쳤어요':'평가를 등록했어요',false,'그림 '+(state.slot+1)+' · '+state.score+'점 · 다시 열어 수정 가능')};
$('next-painting').onclick=()=>{state.slot=(state.slot+1)%4;setScene('review')};
function updateEquipment(){
 const usable=['night','duel'].includes(state.scene),gun=state.weapon==='gun';
 show('crosshair',usable&&state.aiming);
 $('weapon-name').textContent=gun?'권총':'근접 도구';
 document.querySelector('.equipment-icon use').setAttribute('href',gun?'#i-gun':'#i-brush');
 $('cooldown-label').textContent=!usable?(state.scene==='carry'?'그림 운반 중':'잠금 해제 중'):gun?(state.reload>0?'재장전 중':state.ammo+' / 8발'):state.cooldown>0?state.cooldown.toFixed(1)+'초 후 사용':'사용 가능';
 $('cooldown-bar').style.width=(gun?(state.reload>0?1-state.reload/2:1):1-state.cooldown/3)*100+'%';
 $('use-weapon').disabled=!usable||(gun?state.reload>0||!state.aiming:state.cooldown>0);
 $('use-weapon').textContent=!usable?'사용 불가':gun&&!state.aiming?'조준 필요':'사용';
}
$('toggle-aim').onclick=()=>{state.aiming=!state.aiming;$('toggle-aim').textContent=state.aiming?'조준 끄기':'조준 켜기';updateEquipment()};
$('toggle-weapon').onclick=()=>{state.weapon=state.weapon==='gun'?'melee':'gun';$('toggle-weapon').textContent=state.weapon==='gun'?'근접 장비 보기':'권총 보기';updateEquipment()};
$('use-weapon').onclick=()=>{if($('use-weapon').disabled)return;if(state.weapon==='gun'){state.ammo--;if(state.ammo===0)state.reload=2}else state.cooldown=3;updateEquipment()};
$('time-warning').onclick=()=>{state.warning=!state.warning;$('time').textContent=state.warning?'0:09':$('stage').dataset.phase==='night'?'0:38':'1:54';$('time').parentElement.classList.toggle('urgent',state.warning)};
$('show-alert').onclick=()=>toast('내 집에서 인기척!',true,'같은 경보를 한데 모아 알려드려요',2);
$('show-neutral').onclick=()=>toast('친구가 그림을 마쳤어요',false,'새로운 그림을 볼 준비가 되었어요');
$('show-effect').onclick=()=>{const e=document.querySelector('.world-effect');e.classList.remove('flash');void e.offsetWidth;e.classList.add('flash')};
$('long-topic').onclick=()=>{$('topic').textContent=$('topic').textContent.length>20?'달빛 아래 도망가는 치즈':'비 오는 날 우산을 잃어버린 고양이와 그 친구들'};
document.addEventListener('keydown',e=>{
 if(e.target.matches('input,textarea')&&e.key!=='Escape')return;
 if(state.scene==='review'){if(e.key==='Escape')setScene('morning');return}
 if(state.scene==='qte'){if(qteKeys.includes(e.key.toUpperCase())){e.preventDefault();inputQte(e.key.toUpperCase())}return}
 if(state.scene==='carry'&&e.key.toLowerCase()==='r'){setScene('night');toast('그림을 던졌어요',false,'물리 움직임은 Unity에서 확인해야 해요');return}
 if(state.scene==='explore'&&e.key.toUpperCase()===bindings.finish){e.preventDefault();$('interaction').click();return}
 if(['night','carry','morning'].includes(state.scene)&&e.key.toUpperCase()===bindings.interact){e.preventDefault();$('interaction').click();return}
 if(state.scene!=='draw')return;
 if(e.ctrlKey&&e.key.toLowerCase()==='z'){e.preventDefault();$('undo').click();return}
 if(/^[1-8]$/.test(e.key)){state.color=Number(e.key)-1;updateTool()}
 else if(e.key.toUpperCase()===bindings.brush){state.brush=(state.brush+1)%3;updateTool()}
 else if(e.key.toUpperCase()===bindings.eraser)$('eraser').click();
 else if(e.key.toUpperCase()===bindings.finish){e.preventDefault();$('finish').click()}
});
function resize(){const scale=Math.sqrt(innerWidth/1920*innerHeight/1080);document.documentElement.style.setProperty('--scale',scale);$('ui-root').style.width=innerWidth/scale+'px';$('ui-root').style.height=innerHeight/scale+'px'}
window.addEventListener('resize',resize);resize();
const params=new URLSearchParams(location.search),capture=params.get('capture')==='1';
if(capture)document.body.classList.add('capture');
repaint();updateTool();
setScene(params.get('scene')||(params.get('phase')==='night'?'qte':params.get('phase')==='morning'?'review':'draw'));
if(params.has('topic'))$('topic').textContent=params.get('topic');
if(params.get('warning')==='1')$('time-warning').click();
if(params.get('alert')==='1')toast('내 집에서 인기척!',true,'누군가 문 앞에 있어요',2,true);
if(params.get('fail')==='1')failQte();
let last=performance.now();function tick(now){
 const dt=Math.min(.1,(now-last)/1000);last=now;
 if(!capture&&state.scene==='qte'){state.qteRemaining=Math.max(0,state.qteRemaining-dt/12);if(!state.qteRemaining)failQte()}
 $('qte-meter-fill').style.width=state.qteRemaining*100+'%';document.querySelector('.brass-dial').style.setProperty('--remaining',state.qteRemaining*100+'%');
 if(!capture&&state.cooldown>0)state.cooldown=Math.max(0,state.cooldown-dt);
 if(!capture&&state.reload>0){state.reload=Math.max(0,state.reload-dt);if(!state.reload)state.ammo=8}
 updateEquipment();
 requestAnimationFrame(tick)
}requestAnimationFrame(tick);
// Read-only hooks used by the local prototype QA script; these are not Unity connections.
window.hudQA={getState:()=>({scene:state.scene,color:state.color,brush:state.brush,eraser:state.eraser,width:state.width,strokes:state.strokes.length,reviewed:state.reviewed,slot:state.slot,ammo:state.ammo,reload:state.reload,cooldown:state.cooldown,qteStage:state.qteStage,qteIndex:state.qteIndex,failures:state.failures}),setScene};
