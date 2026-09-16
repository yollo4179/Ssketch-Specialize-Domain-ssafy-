// node verify-hud-v9.cjs <bundled node_modules>
const path=require('path'),fs=require('fs'),{pathToFileURL}=require('url');
const {chromium}=require(path.join(process.argv[2],'playwright'));
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--allow-file-access-from-files']});
 const page=await browser.newPage({viewport:{width:1920,height:1080}}),checks=[],errors=[],layouts=[];
 page.on('pageerror',e=>errors.push(e.message));
 const url=pathToFileURL(path.join(__dirname,'ingame-hud-prototype.html')).href;
 function check(v,name){checks.push({name,passed:!!v});if(!v)throw Error(name+' '+errors.join(';'))}
 const state=()=>page.evaluate(()=>hudQA.getState());
 await page.goto(url+'?scene=draw&capture=1');await page.evaluate(()=>document.fonts.ready);
 check(await page.evaluate(()=>typeof hudQA==='object'),'initialization');
 check(await page.evaluate(()=>document.fonts.check('20px Heritage')),'font loaded');
 await page.keyboard.press('x');await page.keyboard.press('2');check(!(await state()).eraser&&(await state()).color===1,'color selection exits eraser as CanvasPainter does');
 await page.keyboard.press('b');check((await state()).brush===1,'B brush cycle');
 await page.keyboard.press('x');await page.locator('.swatch').nth(2).click();check(!(await state()).eraser,'swatch click exits eraser');
 const r=await page.locator('#painting').boundingBox();
 await page.mouse.move(r.x+r.width*.3,r.y+r.height*.3);await page.mouse.down();await page.mouse.move(r.x+r.width*.7,r.y+r.height*.6,{steps:12});await page.mouse.up();
 check((await state()).strokes===1,'stroke on projected world surface');
 await page.keyboard.press('f');check((await state()).scene==='stopped'&&!(await state()).ready,'F stops editing without setting ready');
 check((await state()).strokes===1&&await page.locator('#world-surface').isVisible(),'stopped canvas stays on easel');
 await page.keyboard.press('f');check((await state()).scene==='draw'&&(await state()).strokes===1,'F reopens same drawing');
 await page.keyboard.press('Control+z');check((await state()).strokes===0,'undo retained stroke');
 await page.mouse.move(96,305);await page.mouse.wheel(0,-120);await page.waitForTimeout(100);check((await state()).width>.03,'wheel next-stroke width');
 await page.mouse.click(1450,550);check((await state()).strokes===0,'world outside canvas cannot paint');
 await page.evaluate(()=>{document.getElementById('review-mode').click();document.getElementById('enter-morning').click()});check((await state()).scene==='morning','evaluation no longer auto opens');await page.keyboard.press('e');check((await state()).scene==='review'&&(await state()).slot===0,'E opens gallery review');
 check(await page.locator('#previous-review').isDisabled(),'first previous button disabled');
 await page.locator('#score').fill('8');await page.locator('#comment').fill('제출값 복원 확인');await page.locator('#submit-review').click();
 check((await state()).scene==='review'&&(await state()).slot===1&&(await state()).reviewed===1,'submit stays open and advances to unreviewed');
 await page.locator('#previous-review').click();check(await page.locator('#score').inputValue()==='8'&&await page.locator('#comment').inputValue()==='제출값 복원 확인','submitted score/comment restored');
 await page.locator('#score').fill('9');await page.locator('#next-review').click();await page.locator('#previous-review').click();check(await page.locator('#score').inputValue()==='8','unsubmitted navigation edits not persisted, matching develop');
 await page.locator('#next-review').click();for(let i=0;i<3;i++)await page.locator('#submit-review').click();
 check((await state()).reviewed===4&&(await state()).slot===3&&(await state()).scene==='review','all submitted remain open on current slot');
 check(await page.locator('#next-review').isDisabled(),'last next button disabled');
 await page.locator('#previous-review').click();await page.locator('#submit-review').click();check((await state()).reviewed===4,'edit does not double count');
 await page.keyboard.press('Escape');check((await state()).scene==='morning','Esc closes to world gallery');
 await page.keyboard.press('e');check((await state()).scene==='review','E reopens selected painting list');
 // Offline uses PhaseController's all-reviewed completion, unlike online waiting.
 await page.goto(url+'?capture=1&scene=review');for(let i=0;i<4;i++)await page.locator('#submit-review').click();
 check((await state()).scene==='explore'&&(await state()).round===2,'offline all-four advances next round');
 for(let round=2;round<=3;round++){await page.evaluate(()=>hudQA.setScene('review'));for(let i=0;i<4;i++)await page.locator('#submit-review').click()}
 check((await state()).scene==='result'&&(await state()).round===3,'last offline round does not invent round four');
 // DoorLock choosing -> QTE -> wrong input -> choosing -> fresh challenge.
 await page.goto(url+'?capture=1&scene=lock-choice');
 check(await page.locator('#quiet-detail').textContent()==='5초 안에 10글자 · 경보 없이','padlock correct rules');
 await page.keyboard.press('e');
 check((await state()).scene==='qte'&&await page.locator('.qte-key').count()===10,'E opens ten character single-stage QTE');
 const initialKeys=(await state()).qteKeys.join('');
 await page.keyboard.press('w');
 check((await state()).scene==='lock-choice'&&(await state()).failures===1,'wrong input returns to choices');
 check((await state()).qteKeys.join('')!==initialKeys,'retry gets fresh sample challenge');
 await page.keyboard.press('e');
 await page.keyboard.down((await state()).qteKeys[0]);await page.keyboard.down((await state()).qteKeys[0]);await page.keyboard.up('E');
 check((await state()).qteIndex===1,'keyboard repeat is not a second QTE input');
 for(const k of (await state()).qteKeys.slice(1))await page.keyboard.press(k);
 check((await state()).scene==='night','one successful sequence unlocks, no invented second stage');
 await page.keyboard.press('e');await page.keyboard.press('Escape');check((await state()).scene==='night','Esc cancels choosing');
 await page.keyboard.press('e');await page.keyboard.press('e');await page.keyboard.press('Escape');check((await state()).scene==='night','Esc cancels running QTE');
 await page.goto(url+'?scene=lock-choice&kind=doorlock');await page.keyboard.press('e');
 check((await state()).qteSeconds===3,'doorlock uses three second limit');
 await page.waitForTimeout(3150);
 check((await state()).scene==='lock-choice'&&(await state()).failures===1,'real-time timeout returns to choosing');
 await page.keyboard.down('g');await page.waitForTimeout(250);await page.keyboard.up('g');
 check((await state()).scene==='lock-choice'&&(await state()).forceHold===0,'released force hold resets');
 await page.keyboard.down('g');await page.waitForTimeout(2100);await page.keyboard.up('g');
 check((await state()).scene==='night'&&await page.locator('.toast.alarm').isVisible(),'two-second doorlock force open raises alarm');
 await page.goto(url+'?capture=1&scene=qte');await page.keyboard.down('g');await page.waitForTimeout(1100);await page.keyboard.up('g');
 check((await state()).scene==='qte','force open unavailable during QTE');
 await page.keyboard.press('ArrowUp');check((await state()).qteIndex===0,'non-pool keys ignored');
 const scenes=['explore','draw','stopped','night','carry','lock-choice','qte','morning','review','result','duel','menu','ending'];
 for(const [width,height]of [[1280,720],[1920,1080],[2560,1440]]){
  await page.setViewportSize({width,height});
  for(const scene of scenes){
   await page.goto(url+'?capture=1&scene='+scene);await page.evaluate(()=>document.fonts.ready);
   const panels=await page.evaluate(()=>['paint-kit','drawing-area','objective','interaction','equipment','lock-choice','qte','review-card','drawing-toolbar','game-menu','ending-links','top-stack'].map(id=>(document.getElementById(id)||document.querySelector('.'+id))).filter(e=>!e.hidden&&e.getClientRects().length).map(e=>{const r=e.getBoundingClientRect();return{id:e.id,x:r.x,y:r.y,right:r.right,bottom:r.bottom}}));
   const scale=width/1920,margin=24*scale;
   check(panels.every(r=>r.x>=margin-1&&r.y>=margin-1&&r.right<=width-margin+1&&r.bottom<=height-(r.id==='drawing-area'?12*scale:margin)+1),width+' '+scene+' safe panels');
   check(panels.every((a,i)=>panels.slice(i+1).every(b=>Math.min(a.right,b.right)<=Math.max(a.x,b.x)||Math.min(a.bottom,b.bottom)<=Math.max(a.y,b.y))),width+' '+scene+' no panel overlap');
   if(scene==='draw'){
    const surface=await page.locator('#painting').boundingBox();
    check(Math.abs(surface.x/width-.315618)<.001&&Math.abs(surface.y/height-.076271)<.001,width+' world corners match Unity capture');
    check(panels.every(p=>p.right<surface.x||p.x>surface.x+surface.width||p.bottom<surface.y||p.y>surface.y+surface.height),width+' tools do not cover world canvas');
   }
   layouts.push({width,height,scene,panels});
   if(width===1920)await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-'+scene+'.png')});
   if(width===1280&&scene==='draw')await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-draw-1280.png')});
   if(['qte','lock-choice'].includes(scene)){
    check(await page.evaluate(()=>[...document.querySelectorAll('#qte:not([hidden]) *,#lock-choice:not([hidden]) *')].filter(e=>e.clientWidth>0).every(e=>e.scrollWidth<=e.clientWidth+1)),width+' lock panel internal text fits');
    if(width===1280)await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-'+scene+'-1280.png')});
   }
  }
 }
 await page.setViewportSize({width:1920,height:1080});
 await page.goto(url+'?capture=1&scene=draw&alert=1&topic='+encodeURIComponent('비 오는 날 우산을 잃어버린 고양이와 그 친구들'));await page.evaluate(()=>document.fonts.ready);
 check(await page.evaluate(()=>{const e=document.querySelector('.topic strong'),s=getComputedStyle(e);return s.whiteSpace==='normal'&&s.textOverflow!=='ellipsis'&&e.scrollHeight<=e.clientHeight+1}),'long topic wraps without ellipsis or clipping');
 await page.locator('#alerts-three').evaluate(e=>e.click());
 check(await page.evaluate(()=>{const t=[...document.querySelectorAll('.toast')].map(e=>e.getBoundingClientRect()),s=document.getElementById('painting').getBoundingClientRect(),p=document.querySelector('.progress-panel').getBoundingClientRect();return t.length===3&&t[0].top>=p.bottom+11&&t.every(r=>r.left>s.right)&&t[1].top>=t[0].bottom+5}),'three toasts follow long topic/progress without covering captured canvas');
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-alert.png')});
 await page.goto(url+'?capture=1&scene=review');await page.evaluate(()=>document.fonts.ready);
 await page.locator('#score').fill('8');await page.locator('#submit-review').click();
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-review-next.png')});
 await page.goto(url+'?capture=1&scene=qte');await page.evaluate(()=>document.fonts.ready);
 for(const k of (await state()).qteKeys.slice(0,4))await page.keyboard.press(k);
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-qte-progress.png')});
 await page.keyboard.press('a');await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-lock-retry.png')});
 await page.goto(url+'?capture=1&scene=lock-choice&kind=doorlock');await page.evaluate(()=>document.fonts.ready);
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-doorlock-choice.png')});
 await page.goto(url+'?scene=qte');await page.evaluate(()=>document.fonts.ready);for(const k of (await state()).qteKeys.slice(0,4))await page.keyboard.press(k);await page.waitForTimeout(900);
 check(Number((await page.locator('#qte-seconds').textContent()).replace('초',''))<5,'QTE countdown is visible');
 await page.evaluate(()=>document.body.classList.add('capture'));await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-qte-progress.png')});

 await page.goto(url+'?scene=menu');
 const before=(await state()).phaseSeconds;await page.waitForTimeout(1150);
 check((await state()).menu&&(await state()).phaseSeconds<before-1,'menu does not pause phase timer');
 const ammo=(await state()).ammo;await page.mouse.click(1200,600);check((await state()).ammo===ammo,'menu blocks weapon');
 await page.locator('#open-settings').click();check((await page.locator('#menu-status').textContent()).includes('UI_Settings'),'settings names existing integration boundary');
 await page.keyboard.press('Escape');check(!(await state()).menu,'Esc closes menu');
 await page.keyboard.press('Escape');check((await state()).menu,'Esc opens menu outside blocking UI');
 await page.locator('#resume-game').click();check(!(await state()).menu,'continue closes menu');
 await page.goto(url+'?capture=1&scene=draw');await page.keyboard.press('Escape');check(!(await state()).menu&&(await state()).scene==='draw','drawing ignores menu Esc');
 await page.goto(url+'?capture=1&scene=review');await page.locator('#comment').focus();await page.keyboard.press('Escape');check((await state()).scene==='review'&&!(await state()).menu,'focused input Esc does not cascade to menu');
 await page.locator('#submit-review').focus();await page.keyboard.press('Escape');check((await state()).scene==='morning'&&!(await state()).menu,'review Esc closes review only');
 await page.goto(url+'?capture=1&scene=qte');await page.keyboard.press('Escape');check((await state()).scene==='night'&&!(await state()).menu,'QTE Esc proposal consumes once');
 await page.goto(url+'?capture=1&scene=draw');
 check(await page.evaluate(()=>['drawing-toolbar','interaction','equipment'].every(id=>[...document.querySelectorAll('#'+id+' button')].every(e=>getComputedStyle(e).pointerEvents==='none'))),'HUD prompts do not capture pointer');
 await page.locator('#binding-demo').evaluate(e=>e.click());await page.keyboard.press('p');check((await state()).scene==='stopped','binding demo updates finish input');
 for(const [scene,selector,w,h]of [['draw','.phase-board',420,70],['draw','.progress-panel',420,40],['draw','#drawing-toolbar',320,484],['qte','#qte',520,112],['qte','.qte-key',40,40]]){
 await page.goto(url+'?capture=1&scene='+scene);const b=await page.locator(selector).first().boundingBox();check(Math.abs(b.width-w)<1&&Math.abs(b.height-h)<1,selector+' v8 design footprint');}
 // v8 deeper layout audit: content inside frames, literal text bounds, all alert states.
 const frameAudit=()=>page.evaluate(()=>{
  const out=[];for(const id of ['drawing-toolbar','review-card','qte','lock-choice','game-menu']){
   const root=document.getElementById(id);if(!root.getClientRects().length)continue;
   const r=root.getBoundingClientRect();
   for(const e of root.querySelectorAll('*')){
    const b=e.getBoundingClientRect();if(!b.width||!b.height||getComputedStyle(e).display==='none')continue;
    if(b.left<r.left-1||b.top<r.top-1||b.right>r.right+1||b.bottom>r.bottom+1)out.push(id+':'+(e.id||e.className));
    for(const n of e.childNodes){if(n.nodeType!==3||!n.textContent.trim())continue;
     const range=document.createRange();range.selectNode(n);for(const t of range.getClientRects())if(t.left<r.left-1||t.right>r.right+1||t.top<r.top-1||t.bottom>r.bottom+1)out.push(id+':text '+n.textContent);
    }
   }
  }return out;
 });
 for(const [width,height]of [[1280,720],[1920,1080],[2560,1440]]){
  await page.setViewportSize({width,height});
  for(const scene of ['draw','review','qte','lock-choice','menu']){
   await page.goto(url+'?capture=1&scene='+scene+'&topic='+encodeURIComponent('비 오는 날 우산을 잃어버린 고양이와 그 친구들'));await page.evaluate(()=>document.fonts.ready);
   if(scene==='draw'){await page.keyboard.press('b');await page.keyboard.press('b');}
   await page.locator('#alerts-three').evaluate(e=>e.click());
   const issues=await frameAudit();check(!issues.length,width+' '+scene+' all child/text bounds '+issues.join(','));
   const overlap=await page.evaluate(()=>{
    const t=document.querySelector('.top-stack').getBoundingClientRect();return ['paint-kit','drawing-toolbar','review-card','qte','lock-choice','game-menu'].some(id=>{
     const e=document.getElementById(id);if(!e.getClientRects().length)return false;const r=e.getBoundingClientRect();return Math.min(t.right,r.right)>Math.max(t.left,r.left)&&Math.min(t.bottom,r.bottom)>Math.max(t.top,r.top);
    });
   });check(!overlap,width+' '+scene+' three alerts do not overlap panels');
   await page.screenshot({path:path.join(__dirname,'ingame-hud-v9-stress-'+scene+'-'+width+'.png')});
  }
 }
 await page.goto(url+'?capture=1&scene=draw');
 check(await page.evaluate(()=>{const p=document.getElementById('palette').getBoundingClientRect(),s=[...document.querySelectorAll('.swatch')].map(e=>e.getBoundingClientRect());return s.length===8&&s.every(r=>r.left>=p.left&&r.right<=p.right&&r.top>=p.top&&r.bottom<=p.bottom)&&s[7].left<s[6].left&&s[6].left<s[5].left&&s[0].top<s[1].top&&s[1].top<s[2].top}),'wide palette reference ordering and contained swatches');
 check(await page.locator('#width').isDisabled(),'width indicator is not a misleading draggable input');
 const toolBox=await page.locator('#drawing-toolbar').boundingBox(),oldWidth=(await state()).width;
 await page.mouse.move(toolBox.x+60,toolBox.y+300);await page.mouse.wheel(0,-120);await page.waitForTimeout(100);
 check((await state()).width>oldWidth,'wheel works over read-only tool card without raycast buttons');
 check(await page.evaluate(()=>{const e=document.getElementById('drawing-toolbar'),r=e.getBoundingClientRect(),hit=document.elementFromPoint(r.x+60,r.y+300);return !e.contains(hit)}),'read-only tool card does not intercept drawing raycast');
 for(const [name,w,h] of [['wood-frame',640,320],['paper-frame',640,320],['palette',640,600]]){
 const info=await page.evaluate(async({name})=>{const im=new Image();im.src='v8-art/'+name+'@2x.png';await im.decode();const c=document.createElement('canvas');c.width=im.width;c.height=im.height;const ctx=c.getContext('2d');ctx.drawImage(im,0,0);return {w:im.width,h:im.height,alpha:ctx.getImageData(0,0,1,1).data[3]}},{name});
 check(info.w===w&&info.h===h&&info.alpha===0,name+' transparent 2x Unity sprite export');}
 check(await page.evaluate(()=>[...document.styleSheets].every(s=>!s.href||!s.href.match(/hud-v[4-7]\\.css/))),'no legacy stylesheet imports');
 check(!fs.readFileSync(path.join(__dirname,'hud-v8.css'),'utf8').match(/RoomBrowser|StartScene|select_blank|button_wood_blank/),'no reused project UI texture references');
 check(errors.length===0,'no browser JavaScript errors');
 fs.writeFileSync(path.join(__dirname,'verification-v9.json'),JSON.stringify({checks,errors,layouts},null,2));
 console.log(JSON.stringify({checks:checks.length,failed:checks.filter(c=>!c.passed),errors}));await browser.close();
})().catch(e=>{console.error(e);process.exit(1)});
