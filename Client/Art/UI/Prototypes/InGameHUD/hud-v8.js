'use strict';
const $=id=>document.getElementById(id);
const icon=name=>'<svg aria-hidden="true"><use href="#i-'+name+'"/></svg>';
// Demo data adapters. Replace with CanvasPainter / DrawingConfig / SettingsService at Unity integration.
const bindings={brush:'B',eraser:'X',finish:'F',interact:'E'};
const palette=[['검정','#1f1c21',35,37],['빨강','#d12e29',18,100],['주황','#f28c2e',40,166],['노랑','#f2d147',110,208],['초록','#5c9952',188,186],['파랑','#4d80d9',226,118],['보라','#8c59b3',156,87],['흰색','#fafaf5',96,98]];
const brushes=[['일반 붓','brush','부드럽게 이어 그리기'],['스프레이','spray','작은 물감 입자를 뿌려요'],['스테디 펜','pen','흔들림을 줄여 선을 그려요']];
const sceneNames={explore:'낮 · 탐색',draw:'그리기',stopped:'편집 종료',night:'밤 · 탐색',carry:'그림 운반','lock-choice':'문 앞 · 선택',qte:'잠금 해제',morning:'아침 · 탐색',review:'평가 입력',result:'평가 결과',duel:'결투'};
const state={scene:'draw',color:0,brush:0,eraser:false,width:.030,strokes:[],active:null,reviewed:0,score:5,comment:'',qteIndex:0,qteStage:1,failures:0,qteRemaining:1,qteLast:0,cooldown:0,toastTimers:[],warning:false};
Object.assign(state,{slot:0,reviews:[null,null,null,null],aiming:false,weapon:'gun',ammo:6,reload:0,lockKind:new URLSearchParams(location.search).get('kind')==='doorlock'?'doorlock':'padlock',forceHold:0,forceHeld:false,reviewMode:'offline',round:1,menu:false,phaseSeconds:36,ending:false});
const canvas=$('painting'),ctx=canvas.getContext('2d');
// Draw only over the photographed world canvas. No separate screen-space painting window.
const surfaceCorners=[[.415247858,.370001137],[.5847522,.370001137],[.6045314,.80292654],[.3954686,.80292654]];
// Homography maps UV onto the four corners measured with Camera.WorldToScreenPoint.
let h, inv;
function inverse3(m){const[a,b,c,d,e,f,g,k,i]=m;const v=[e*i-f*k,c*k-b*i,b*f-c*e,f*g-d*i,a*i-c*g,c*d-a*f,d*k-e*g,b*g-a*k,a*e-b*d];const det=a*v[0]+b*v[3]+c*v[6];return v.map(n=>n/det)}
function project(m,x,y){const z=m[6]*x+m[7]*y+m[8];return{x:(m[0]*x+m[1]*y+m[2])/z,y:(m[3]*x+m[4]*y+m[5])/z}}
function fitSurface(){
 const p=surfaceCorners.map(([x,y])=>[x*innerWidth,y*innerHeight]),[[x0,y0],[x1,y1],[x2,y2],[x3,y3]]=p;
 const dx1=x1-x2,dx2=x3-x2,dx3=x0-x1+x2-x3,dy1=y1-y2,dy2=y3-y2,dy3=y0-y1+y2-y3,det=dx1*dy2-dx2*dy1;
 const g=(dx3*dy2-dx2*dy3)/det,k=(dx1*dy3-dx3*dy1)/det;
 h=[x1-x0+g*x1,x3-x0+k*x3,x0,y1-y0+g*y1,y3-y0+k*y3,y0,g,k,1];inv=inverse3(h);
 const[a,b,c,d,e,f]=h,w=canvas.width,t=canvas.height;
 canvas.style.transform='matrix3d('+[a/w,d/w,0,g/w,b/t,e/t,0,k/t,0,0,1,0,c,f,0,1].join(',')+')';
}
function canvasPoint(e){const p=project(inv,e.clientX,e.clientY);return{x:p.x*canvas.width,y:p.y*canvas.height}}
function inside(p){return p.x>=0&&p.y>=0&&p.x<=canvas.width&&p.y<=canvas.height}

function drawStroke(c,s){
  c.globalCompositeOperation=s.eraser?'destination-out':'source-over';c.strokeStyle=s.color;c.fillStyle=c.strokeStyle;c.lineWidth=s.width*canvas.height*(s.eraser?2:1);c.lineCap='round';c.lineJoin='round';
  if(s.brush===1&&!s.eraser){for(let i=0;i<s.points.length;i++){const p=s.points[i];for(let j=0;j<8;j++){const a=(i*17+j*43)*2.399,r=(j+1)/8*c.lineWidth*.8;c.beginPath();c.arc(p.x+Math.cos(a)*r,p.y+Math.sin(a)*r,Math.max(1,c.lineWidth*.085),0,Math.PI*2);c.fill()}}}
  else{c.beginPath();s.points.forEach((p,i)=>i?c.lineTo(p.x,p.y):c.moveTo(p.x,p.y));if(s.points.length===1)c.lineTo(s.points[0].x+.1,s.points[0].y);c.stroke()}
}
function repaint(){ctx.globalCompositeOperation='source-over';ctx.clearRect(0,0,canvas.width,canvas.height);state.strokes.forEach(s=>drawStroke(ctx,s));if(state.active)drawStroke(ctx,state.active);$('undo').disabled=!state.strokes.length;updateReviewImage()}
function updateReviewImage(){const c=$('review-painting').getContext('2d');c.clearRect(0,0,820,1060);c.fillStyle='#e5dfd2';c.fillRect(0,0,820,1060);if(state.slot===0)c.drawImage(canvas,0,0);else{c.strokeStyle=['','#aa6c53','#879761','#578492'][state.slot];c.lineWidth=18;c.lineCap='round';for(let i=0;i<state.slot+1;i++){c.beginPath();c.moveTo(150,290+i*130);c.lineTo(660-i*55,350+i*130);c.stroke()}}}

function updateTool(){
  document.querySelectorAll('.swatch').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===state.color&&!state.eraser)));
  document.querySelectorAll('.tool-choice').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===state.brush&&!state.eraser)));
  $('color-name').textContent=palette[state.color][0]+' · '+(state.color+1);
  $('tool-name').textContent=state.eraser?'지우개':brushes[state.brush][0];
  $('tool-description').textContent=state.eraser?'내 그림을 지우고 다시 그려요':brushes[state.brush][2];
  $('eraser').classList.toggle('active',state.eraser);$('eraser').setAttribute('aria-pressed',String(state.eraser));$('eraser').querySelector('i').textContent=state.eraser?'ON':'OFF';
  $('width').value=Math.round(state.width*1000);$('width-value').textContent=Math.round((state.width-.008)/.112*100)+'%';
  $('stroke-sample').style.setProperty('--stroke',Math.max(3,state.width*180)+'px');$('stroke-sample').style.setProperty('--paint',state.eraser?'#d8caa9':palette[state.color][1]);
}
palette.forEach(([name,color,x,y],i)=>{const b=document.createElement('button');b.className='swatch';b.style.cssText='--x:'+Math.round(x*1.1)+'px;--y:'+Math.round(y*1.1)+'px;--color:'+color;b.setAttribute('aria-label',(i+1)+'번 '+name);b.innerHTML='<kbd>'+(i+1)+'</kbd>';b.onclick=()=>{state.color=i;state.eraser=false;updateTool()};$('palette').append(b)});
brushes.forEach(([name,id],i)=>{const b=document.createElement('button');b.className='tool-choice';b.setAttribute('aria-label',name);b.innerHTML=icon(id);b.onclick=()=>{state.brush=i;updateTool()};$('tool-buttons').append(b)});
document.querySelectorAll('[data-binding]').forEach(k=>k.textContent=bindings[k.dataset.binding]);
$('eraser').onclick=()=>{state.eraser=!state.eraser;updateTool()};
$('width').disabled=true; // Read-only width indicator; wheel owns this action in the game.
$('undo').onclick=()=>{if(state.strokes.length){state.strokes.pop();repaint();$('drawing-status').textContent='마지막 한 획을 되돌렸어요'}};
canvas.addEventListener('pointerdown',e=>{const p=canvasPoint(e);if(state.scene!=='draw'||e.button!==0||!inside(p))return;canvas.setPointerCapture(e.pointerId);state.active={color:palette[state.color][1],brush:state.brush,width:state.width,eraser:state.eraser,points:[p]};repaint()});
canvas.addEventListener('pointermove',e=>{
 const p=canvasPoint(e),c=$('brush-cursor');c.style.display=inside(p)?'block':'none';c.style.left=e.clientX+'px';c.style.top=e.clientY+'px';
 const w=state.width*innerHeight*(surfaceCorners[2][1]-surfaceCorners[0][1])*(state.eraser?2:1);c.style.width=c.style.height=w+'px';
 if(!state.active||!inside(p))return;let point=p;if(state.active.brush===2){const old=state.active.points.at(-1);point={x:old.x+(p.x-old.x)*.35,y:old.y+(p.y-old.y)*.35}}state.active.points.push(point);repaint()
});

function commitStroke(){if(state.active){state.strokes.push(state.active);state.active=null;repaint();$('drawing-status').textContent='한 획을 더했어요 · 다음 선도 이어 그려요'}}
canvas.addEventListener('pointerup',commitStroke);canvas.addEventListener('pointercancel',commitStroke);canvas.addEventListener('pointerleave',()=>$('brush-cursor').style.display='none');
function onWheel(e){if(state.scene!=='draw')return;e.preventDefault();state.width=Math.max(.008,Math.min(.120,state.width+(e.deltaY<0?.004:-.004)));updateTool()}
// A read-only toolbar does not become a raycast blocker just to receive wheel input.
document.addEventListener('wheel',e=>{const r=$('drawing-toolbar').getBoundingClientRect();if(e.clientX>=r.left&&e.clientX<=r.right&&e.clientY>=r.top&&e.clientY<=r.bottom)onWheel(e)},{passive:false});
canvas.addEventListener('wheel',onWheel,{passive:false});$('paint-kit').addEventListener('wheel',onWheel,{passive:false});$('drawing-toolbar').addEventListener('wheel',onWheel,{passive:false});
const scenes=Object.keys(sceneNames);
const previewToggle=document.createElement('button');previewToggle.id='toggle-preview';previewToggle.textContent='시안 조작 · 상태 펼치기';previewToggle.setAttribute('aria-expanded','false');document.querySelector('.preview-controls').prepend(previewToggle);
previewToggle.onclick=()=>{const open=document.querySelector('.preview-controls').classList.toggle('open');previewToggle.setAttribute('aria-expanded',String(open));previewToggle.textContent=open?'조작판 접기':'시안 조작 · 상태 펼치기'};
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
 const visibleLimit=3;
 while($('toasts').children.length>visibleLimit)$('toasts').firstElementChild.remove();
 if(!hold)state.toastTimers.push(setTimeout(()=>{node.classList.add('leaving');state.toastTimers.push(setTimeout(()=>node.remove(),120))},3500));
}
function updateProgress(){
 const morning=['morning','review'].includes(state.scene);
 $('progress-label').textContent=morning?'내 평가 진행':'준비 현황';
 $('progress-detail').textContent=morning?'평가 '+state.reviewed+' / 4 · 전시장 그림 앞에서 '+bindings.interact:'준비 3 / 4 · '+bindings.finish+' 편집 종료';
 $('progress-tokens').hidden=true;
}
function showReview(){
 document.querySelector('.review-form small').textContent=state.reviewMode==='offline'?'Esc 닫기 · 네 점 모두 등록하면 다음 라운드':'Esc 닫기 · 서버 페이즈가 끝나기 전 수정 가능';
 const saved=state.reviews[state.slot];$('score').value=saved?saved.score:5;$('score-output').textContent=$('score').value;$('comment').value=saved?saved.comment:'';
 $('review-number').textContent=state.slot+1;document.querySelector('.review-art span').textContent=saved?'평가 등록됨 · 수정 가능':'아직 평가하지 않은 그림';
 $('previous-review').disabled=state.slot===0;$('next-review').disabled=state.slot===3;
 $('submit-review').textContent=saved?'평가 수정':'평가 등록';$('review-progress').textContent='등록 '+state.reviewed+' / 4';
 $('review-topic').textContent=$('topic').textContent;updateComment();updateReviewImage();updateProgress();
}
function setScene(scene){
 document.querySelector('.preview-controls').classList.remove('open');previewToggle.setAttribute('aria-expanded','false');previewToggle.textContent='시안 조작 · 상태 펼치기';
 closeMenu();state.ending=false;show('ending-links',false);if(!scenes.includes(scene))scene='draw';commitStroke();state.scene=scene;clearToasts();state.warning=false;$('time').parentElement.classList.remove('urgent');$('brush-cursor').style.display='none';
 const night=['night','carry','lock-choice','qte','duel'].includes(scene),morning=['morning','review','result'].includes(scene),cinema=['result','duel'].includes(scene),drawing=scene==='draw';
 $('stage').dataset.scene=scene;$('stage').dataset.phase=night?'night':morning?'morning':'day';
 document.querySelector('.world').style.backgroundImage="url('"+(['lock-choice','qte'].includes(scene)?'unity-v6-door-clean.png':night?'unity-v5-night-mid.png':morning?'unity-v7-gallery-front-1.png':'unity-v7-draw-safe.png')+"')";
 $('phase-name').textContent=night?'밤 · 그림 도둑':morning?'아침 · 그림 평가':'낮 · 그림 그리기';state.phaseSeconds=night?90:morning?42:114;$('time').textContent=night?'1:30':morning?'0:42':'1:54';
 $('stage').querySelector('.phase-icon use').setAttribute('href',night?'#i-moon':'#i-sun');
 document.querySelector('.top-stack').hidden=cinema;document.querySelector('.progress-panel').hidden=night||cinema;
 document.querySelector('.self-tag').hidden=cinema||scene==='review';
 $('self-label').textContent=drawing?'이젤 편집 중':night?'밤의 마을':morning?'마을 전시장':'내 이젤';
 $('self-detail').textContent=drawing?'시점 고정 · 커서로 붓질':night?'잠금 해제 · 운반 · 보강':morning?'E로 선택한 그림부터 다시 열기':'F로 언제든 이어 그리기';
 show('drawing-rail',drawing);show('paint-kit',drawing);show('drawing-toolbar',drawing);show('menu-hint',!drawing&&!['qte','lock-choice','review'].includes(scene)&&!cinema);show('drawing-area',drawing);show('world-surface',drawing||scene==='stopped');show('qte',scene==='qte');show('lock-choice',scene==='lock-choice');show('review-card',scene==='review');show('cinematic',cinema);
 const exploring=['explore','stopped','night','carry','morning'].includes(scene);show('objective',exploring);show('interaction',exploring);show('equipment',night&&!['qte','lock-choice'].includes(scene));updateEquipment();
 $('objective-title').textContent=night?'밤에는 그림이 집에 걸려 있어요':morning?'평가 목록을 다시 열 수 있어요':scene==='stopped'?'그리기를 멈췄어요':'이젤의 캔버스에 직접 그려요';
 $('objective-detail').textContent=night?'내 그림은 보강, 다른 그림은 훼손 대상입니다.':morning?'그림 앞에서 E · 평가 창에서는 좌우로 이동':scene==='stopped'?'캔버스는 그대로 남아요. 준비는 월드 콘솔에서 별도로 합니다.':'F는 편집 시작·종료입니다. 준비 완료와 다릅니다.';
 $('interaction').querySelector('span').textContent=scene==='carry'?'그림 놓기 · R 던지기':night?lockRule().name+' · 상대하기':morning?'그림 '+(state.slot+1)+' · 평가 열기':'그리기 시작';
 $('interaction').querySelector('kbd').textContent=['explore','stopped'].includes(scene)?bindings.finish:bindings.interact;
 if(scene==='carry'){$('objective-title').textContent='그림 운반 중';$('objective-detail').textContent='운반 중에는 장비를 사용할 수 없어요.'}
 updateProgress();document.querySelectorAll('button[data-scene]').forEach(b=>b.classList.toggle('active',b.dataset.scene===scene));
 if(scene==='qte'){state.qteIndex=0;state.qteStage=1;state.qteRemaining=1;state.qteLast=performance.now();renderQte()}
 state.forceHold=0;state.forceHeld=false;renderLockChoice();$('round-label').textContent='Round '+state.round+' / 3';
 if(scene==='review'){showReview();$('review-feedback').textContent='등록하면 다음 미평가 그림으로 이동해요.'}
 if(cinema){$('cinema-title').textContent=scene==='duel'?'동점 · 결투':'평가 결과';$('cinema-main').textContent=scene==='duel'?'남은 참가자 2 / 2':'그림 1 · 평균 8.0점';$('cinema-sub').textContent='표시 예시 · 실제 결과 데이터 연결 전'}
 $('preview-note').textContent='v8 · 신규 목재 UI / 첨부 팔레트 형태 / Unity 이식 설계 · 로컬 HTML 시안 / 입력·네트워크 미연결';
 fitSurface();
}

// SecurityRules / DoorLock: ten characters, one stage, failure returns to Choosing.
// These local example sequences are NOT server-issued challenges.
const qtePool=['Q','W','E','R','A','S','D','F'];
const qteSamples=['FAFQDWFSFD','EQWRAFSDFE','DSRQAFEWQA'];
const lockRules={padlock:{name:'자물쇠',seconds:5,hold:1},doorlock:{name:'도어락',seconds:3,hold:2}};
const lockRule=()=>lockRules[state.lockKind];
const currentKeys=()=>qteSamples[state.failures%qteSamples.length].split('');
function renderLockChoice(){
 const r=lockRule();$('lock-title').textContent=r.name+'가 걸려 있어요';
 $('quiet-detail').textContent=r.seconds+'초 안에 10글자 · 경보 없이';
 $('force-detail').textContent='G를 '+r.hold+'초 유지 · 집주인에게 경보';
 $('lock-feedback').textContent=state.failures?'해제 실패 '+state.failures+'회 · 다시 방법을 골라주세요':'조용히 풀까요, 힘으로 열까요?';
 $('lock-feedback').classList.toggle('retry',state.failures>0);
 $('lock-kind').textContent='종류 바꾸기 · 현재 '+r.name;
}
function renderQte(){
 $('qte-title').textContent=lockRule().name+' 풀기';
 $('qte-step').textContent=state.qteIndex+' / 10';
 $('qte-hint').textContent='밑줄 친 글자부터 차례대로 눌러요';
 $('qte-keys').innerHTML=currentKeys().map((k,i)=>'<span class="qte-key '+(i<state.qteIndex?'done':i===state.qteIndex?'next':'')+'" '+(i===state.qteIndex?'aria-current="step"':'')+'><b>'+k+'</b>'+(i<state.qteIndex?'<i>✓</i>':'')+'</span>').join('');
}
function failQte(){
 state.failures++;state.qteIndex=0;state.qteRemaining=1;setScene('lock-choice');
}
function inputQte(key){
 if(!capture&&(performance.now()-state.qteLast)/1000>=lockRule().seconds){failQte();return}
 if(key!==currentKeys()[state.qteIndex]){failQte();return}
 state.qteIndex++;
 if(state.qteIndex===10){state.failures=0;setScene('night');toast('문이 열렸어요',false,'경보 없이 조용히 해제했어요');return}
 renderQte();
}
function cancelLock(){state.failures=0;setScene('night');toast('문에서 손을 뗐어요')}
function forceOpen(){state.failures=0;setScene('night');toast('문을 억지로 열었어요',true,'집주인에게 경보가 울립니다')}
$('quiet-open').onclick=()=>setScene('qte');
$('cancel-choice').onclick=cancelLock;
$('lock-kind').onclick=()=>{state.lockKind=state.lockKind==='padlock'?'doorlock':'padlock';state.failures=0;setScene('lock-choice')};
function holdForce(on){state.forceHeld=on;state.forceHold=0;$('force-fill').style.width='0%'}
$('force-open').addEventListener('pointerdown',e=>{if(e.button!==0)return;e.currentTarget.setPointerCapture(e.pointerId);holdForce(true)});
for(const event of ['pointerup','pointercancel','lostpointercapture'])$('force-open').addEventListener(event,()=>holdForce(false));
window.addEventListener('blur',()=>holdForce(false));
document.addEventListener('keyup',e=>{if(e.key.toLowerCase()==='g')holdForce(false)});
$('review-mode').onclick=()=>{state.reviewMode=state.reviewMode==='offline'?'online':'offline';$('review-mode').textContent='평가 모드 · '+(state.reviewMode==='offline'?'오프라인':'온라인 대기');showReview()};
$('interaction').onclick=()=>setScene(state.scene==='carry'?'night':state.scene==='night'?'lock-choice':state.scene==='morning'?'review':'draw');
$('finish').onclick=()=>{setScene('stopped')};
$('cancel-qte').onclick=cancelLock;
$('close-review').onclick=()=>setScene('morning');
$('score').oninput=e=>$('score-output').textContent=e.target.value;
function updateComment(){$('comment-count').textContent=$('comment').value.length+' / 100'}
$('comment').oninput=updateComment;
$('submit-review').onclick=()=>{
 const submittedSlot=state.slot;state.reviews[submittedSlot]={score:Number($('score').value),comment:$('comment').value};state.reviewed=state.reviews.filter(Boolean).length;
 // Current UI_MorningReview list behavior; offline PhaseController advances after AllReviewed.
 if(state.reviewed===4&&state.reviewMode==='offline'){
  if(state.round>=3){setScene('result');toast('마지막 평가를 마쳤어요',false,'최종 결과 수치는 연결 전인 표시 예시입니다');return}
  state.round++;state.reviews=[null,null,null,null];state.reviewed=0;state.slot=0;state.strokes=[];repaint();$('topic').textContent=['','잠든 찻잔','비 오는 날의 고양이','달빛 아래 작은 정원'][state.round];setScene('explore');toast('다음 라운드가 시작됐어요',false,'오프라인 평가 완료 · 주제와 결과는 시안용 예시');return
 }
 for(let offset=1;offset<4;offset++){const candidate=(state.slot+offset)%4;if(!state.reviews[candidate]){state.slot=candidate;break}}
 showReview();$('review-feedback').textContent='그림 '+(submittedSlot+1)+' 평가를 등록했어요'+(state.reviewed===4?' · 결과 페이즈 전까지 수정 가능':'');
};
$('previous-review').onclick=()=>{if(state.slot>0){state.slot--;showReview();$('review-feedback').textContent='등록하지 않은 변경은 저장되지 않아요'}};
$('next-review').onclick=()=>{if(state.slot<3){state.slot++;showReview();$('review-feedback').textContent='등록하지 않은 변경은 저장되지 않아요'}};
$('next-painting').onclick=()=>{state.slot=0;setScene('review')};
$('enter-morning').onclick=()=>{state.slot=0;setScene('morning')};

function updateEquipment(){
 const usable=!state.menu&&['night','duel'].includes(state.scene),gun=state.weapon==='gun';
 show('crosshair',usable&&state.aiming);
 $('weapon-name').textContent=gun?'권총':'근접 도구';
 document.querySelector('.equipment-icon use').setAttribute('href',gun?'#i-gun':'#i-brush');
 $('cooldown-label').textContent=!usable?(state.menu?'메뉴 열림 · 사용 잠김':state.scene==='carry'?'그림 운반 중':'잠금 해제 중'):gun?(state.reload>0?'재장전 중':state.ammo+' / 8발'):state.cooldown>0?state.cooldown.toFixed(1)+'초 후 사용':'사용 가능';
 $('cooldown-bar').style.width=(gun?(state.reload>0?1-state.reload/2:1):1-state.cooldown/3)*100+'%';
 $('use-weapon').disabled=!usable||(gun?state.reload>0||!state.aiming:state.cooldown>0);
 $('use-weapon').textContent=!usable?'사용 불가':gun&&!state.aiming?'조준 필요':'사용';
}
$('toggle-aim').onclick=()=>{state.aiming=!state.aiming;$('toggle-aim').textContent=state.aiming?'조준 끄기':'조준 켜기';updateEquipment()};
$('toggle-weapon').onclick=()=>{state.weapon=state.weapon==='gun'?'melee':'gun';$('toggle-weapon').textContent=state.weapon==='gun'?'근접 장비 보기':'권총 보기';updateEquipment()};
$('use-weapon').onclick=()=>{if($('use-weapon').disabled)return;if(state.weapon==='gun'){state.ammo--;if(state.ammo===0)state.reload=2}else state.cooldown=3;updateEquipment()};
$('time-warning').onclick=()=>{state.warning=!state.warning;state.phaseSeconds=state.warning?9:114;$('time').textContent=state.warning?'0:09':$('stage').dataset.phase==='night'?'0:38':'1:54';$('time').parentElement.classList.toggle('urgent',state.warning)};
$('show-alert').onclick=()=>toast('내 집에서 인기척!',true,'같은 경보를 한데 모아 알려드려요',2);
$('show-neutral').onclick=()=>toast('그리기 연결됨',false,'현재 상태에서 편집할 수 있어요');
$('show-effect').onclick=()=>{const e=document.querySelector('.world-effect');e.classList.remove('flash');void e.offsetWidth;e.classList.add('flash')};
$('long-topic').onclick=()=>{$('topic').textContent=$('topic').textContent.length>20?'잠든 찻잔':'비 오는 날 우산을 잃어버린 고양이와 그 친구들';if(state.scene==='review')showReview()};
document.addEventListener('keydown',e=>{
 if(e.target.matches('input,textarea')&&e.key!=='Escape')return;
 if(state.menu){if(e.key==='Escape'){e.preventDefault();closeMenu()}return}
 if(state.scene==='review'){if(e.key==='Escape'&&!e.target.matches('input,textarea'))setScene('morning');return}
 if(['lock-choice','qte'].includes(state.scene)){
  if(e.repeat)return;
  if(e.key==='Escape'){e.preventDefault();cancelLock();return}
  const key=e.key.toUpperCase();
  if(state.scene==='lock-choice'){if(key==='E'){e.preventDefault();setScene('qte')}else if(key==='G'){e.preventDefault();holdForce(true)}return}
  if(qtePool.includes(key)){e.preventDefault();inputQte(key)}return
 }
 if(state.scene==='carry'&&e.key.toLowerCase()==='r'){setScene('night');toast('그림을 던졌어요',false,'물리 움직임은 Unity에서 확인해야 해요');return}
 if(['explore','stopped'].includes(state.scene)&&e.key.toUpperCase()===bindings.finish){e.preventDefault();$('interaction').click();return}
 if(['night','carry','morning'].includes(state.scene)&&e.key.toUpperCase()===bindings.interact){e.preventDefault();$('interaction').click();return}
 if(e.key==='Escape'){e.preventDefault();if(state.scene!=='draw')openMenu();return}
 if(state.scene!=='draw')return;
 if(e.ctrlKey&&e.key.toLowerCase()==='z'){e.preventDefault();$('undo').click();return}
 if(/^[1-8]$/.test(e.key)){state.color=Number(e.key)-1;state.eraser=false;updateTool()}
 else if(e.key.toUpperCase()===bindings.brush){state.brush=(state.brush+1)%3;updateTool()}
 else if(e.key.toUpperCase()===bindings.eraser)$('eraser').click();
 else if(e.key.toUpperCase()===bindings.finish){e.preventDefault();$('finish').click()}
});

function openMenu(){
 if(state.scene==='draw'||state.scene==='review')return false;
 state.menu=true;$('stage').dataset.menu='true';show('menu-scrim',true);show('game-menu',true);$('menu-status').textContent='';state.forceHeld=false;updateEquipment();return true;
}
function closeMenu(){state.menu=false;$('stage').dataset.menu='false';show('menu-scrim',false);show('game-menu',false)}
$('resume-game').onclick=closeMenu;
$('preview-menu').onclick=()=>{setScene('night');openMenu()};
$('open-settings').onclick=()=>{$('menu-status').textContent='기존 UI_Settings 연결 지점입니다. 이 시안에서는 설정값을 변경하지 않습니다.'};
$('leave-game').onclick=()=>{$('menu-status').textContent='퇴장 요청 → 연결 정리 → 메인화면. HTML 시안은 실제 접속을 종료하지 않습니다.'};
$('preview-ending').onclick=()=>{setScene('result');state.ending=true;show('ending-links',true);$('cinema-title').textContent='최종 결과';$('cinema-main').textContent='한 판의 그림이 완성됐어요';$('cinema-sub').textContent='종료 이동 버튼 배치 예시'};
$('return-waiting').onclick=()=>{$('cinema-sub').textContent='대기방 씬 이동 연결 예시 · 실제 이동은 하지 않습니다'};
$('return-main').onclick=()=>{$('cinema-sub').textContent='퇴장·연결 정리 후 메인화면 이동 연결 예시'};
$('alerts-three').onclick=()=>{clearToasts();toast('내 집에서 인기척!',true,'',2,true);toast('문이 열렸어요',false,'',1,true);toast('새 그림이 전시장에 걸렸어요',false,'',1,true)};
$('binding-demo').onclick=()=>{bindings.finish=bindings.finish==='F'?'P':'F';document.querySelectorAll('[data-binding]').forEach(k=>k.textContent=bindings[k.dataset.binding]);updateProgress();if(['explore','stopped'].includes(state.scene))$('interaction').querySelector('kbd').textContent=bindings.finish};
document.querySelectorAll('#drawing-toolbar button,#drawing-area button,#interaction,#qte button,#lock-choice button,#equipment button').forEach(e=>e.tabIndex=-1);

function resize(){const scale=Math.sqrt(innerWidth/1920*innerHeight/1080);document.documentElement.style.setProperty('--scale',scale);$('ui-root').style.width=innerWidth/scale+'px';$('ui-root').style.height=innerHeight/scale+'px';fitSurface()}
window.addEventListener('resize',resize);resize();
const params=new URLSearchParams(location.search),capture=params.get('capture')==='1';
if(capture)document.body.classList.add('capture');
// Optional hand-drawn sample for composition review, not a server/player painting.
if(params.get('sample')==='1'){
 const line=(color,width,points)=>state.strokes.push({color,width,brush:0,eraser:false,points:points.map(([x,y])=>({x,y}))});
 line('#638987',.033,[[214,458],[226,600],[258,664],[330,703],[437,704],[510,672],[551,610],[571,458]]);
 line('#638987',.024,[[216,458],[266,433],[361,424],[469,430],[566,456],[524,483],[411,493],[307,485],[216,458]]);
 line('#638987',.032,[[563,494],[629,483],[663,509],[667,553],[638,591],[557,612]]);
 line('#b97754',.024,[[279,463],[336,451],[434,451],[498,465]]);
 line('#51483e',.018,[[297,549],[321,565],[349,548]]);
 line('#51483e',.018,[[426,549],[451,565],[476,548]]);
 line('#cf9276',.030,[[272,591],[297,593]]);line('#cf9276',.030,[[483,591],[507,590]]);
 line('#b3a186',.020,[[345,370],[327,340],[346,312],[341,282]]);
 line('#b3a186',.020,[[436,371],[452,340],[435,312],[448,277]]);
 line('#8eac9a',.022,[[177,738],[259,761],[391,775],[533,760],[616,735]]);
}
repaint();updateTool();
setScene(params.get('scene')==='menu'?'night':params.get('scene')||(params.get('phase')==='night'?'qte':params.get('phase')==='morning'?'morning':'draw'));
if(params.get('scene')==='menu')openMenu();
if(params.get('scene')==='ending')$('preview-ending').click();
if(params.has('topic')){$('topic').textContent=params.get('topic');if(state.scene==='review')showReview()}
if(params.get('warning')==='1')$('time-warning').click();
if(params.get('alert')==='1')toast('내 집에서 인기척!',true,'누군가 문 앞에 있어요',2,true);
if(params.get('fail')==='1')failQte();
let last=performance.now();function tick(now){
 const dt=Math.min(.1,(now-last)/1000);last=now;
 if(!capture&&state.phaseSeconds>0){state.phaseSeconds=Math.max(0,state.phaseSeconds-dt);const n=Math.ceil(state.phaseSeconds);$('time').textContent=Math.floor(n/60)+':'+String(n%60).padStart(2,'0');$('time').parentElement.classList.toggle('urgent',n<=10)}
 if(!capture&&state.scene==='qte'){state.qteRemaining=Math.max(0,1-(now-state.qteLast)/1000/lockRule().seconds);if(!state.qteRemaining)failQte()}
 $('qte-meter-fill').style.width=state.qteRemaining*100+'%';
 $('qte-seconds').textContent=(state.qteRemaining*lockRule().seconds).toFixed(1)+'초';
 $('qte').classList.toggle('urgent',state.qteRemaining<.3);
 if(state.scene==='lock-choice'&&state.forceHeld){state.forceHold+=dt;$('force-fill').style.width=Math.min(1,state.forceHold/lockRule().hold)*100+'%';if(state.forceHold>=lockRule().hold)forceOpen()}
 if(!capture&&state.cooldown>0)state.cooldown=Math.max(0,state.cooldown-dt);
 if(!capture&&state.reload>0){state.reload=Math.max(0,state.reload-dt);if(!state.reload)state.ammo=8}
 updateEquipment();
 requestAnimationFrame(tick)
}requestAnimationFrame(tick);
// Read-only hooks used by the local prototype QA script; these are not Unity connections.
window.hudQA={getState:()=>({scene:state.scene,color:state.color,brush:state.brush,eraser:state.eraser,width:state.width,strokes:state.strokes.length,reviewed:state.reviewed,slot:state.slot,ammo:state.ammo,reload:state.reload,cooldown:state.cooldown,ready:false,surfaceCorners,qteStage:state.qteStage,qteIndex:state.qteIndex,failures:state.failures,lockKind:state.lockKind,qteKeys:currentKeys(),qteSeconds:lockRule().seconds,forceHold:state.forceHold,reviewMode:state.reviewMode,round:state.round,menu:state.menu,phaseSeconds:state.phaseSeconds,ending:state.ending}),setScene};
