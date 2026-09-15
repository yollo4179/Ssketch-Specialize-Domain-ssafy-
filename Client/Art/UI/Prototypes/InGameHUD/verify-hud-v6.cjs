// node verify-hud-v6.cjs <bundled node_modules>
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
 await page.mouse.wheel(0,-120);check((await state()).width>.03,'wheel next-stroke width');
 await page.mouse.click(1300,550);check((await state()).strokes===0,'world outside canvas cannot paint');
 await page.evaluate(()=>{document.getElementById('review-mode').click();document.getElementById('enter-morning').click()});check((await state()).scene==='review'&&(await state()).slot===0,'evaluation phase automatically opens first slot');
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
 const scenes=['explore','draw','stopped','night','carry','lock-choice','qte','morning','review','result','duel'];
 for(const [width,height]of [[1280,720],[1920,1080],[2560,1440]]){
  await page.setViewportSize({width,height});
  for(const scene of scenes){
   await page.goto(url+'?capture=1&scene='+scene);await page.evaluate(()=>document.fonts.ready);
   const panels=await page.evaluate(()=>['paint-kit','drawing-area','objective','interaction','equipment','lock-choice','qte','review-card'].map(id=>document.getElementById(id)).filter(e=>!e.hidden).map(e=>{const r=e.getBoundingClientRect();return{id:e.id,x:r.x,y:r.y,right:r.right,bottom:r.bottom}}));
   const scale=width/1920,margin=24*scale;
   check(panels.every(r=>r.x>=margin-1&&r.y>=margin-1&&r.right<=width-margin+1&&r.bottom<=height-margin+1),width+' '+scene+' safe panels');
   check(panels.every((a,i)=>panels.slice(i+1).every(b=>Math.min(a.right,b.right)<=Math.max(a.x,b.x)||Math.min(a.bottom,b.bottom)<=Math.max(a.y,b.y))),width+' '+scene+' no panel overlap');
   if(scene==='draw'){
    const surface=await page.locator('#painting').boundingBox();
    check(Math.abs(surface.x/width-.40307945)<.001&&Math.abs(surface.y/height-.166481525)<.001,width+' world corners match Unity capture');
    check(panels.every(p=>p.right<surface.x||p.x>surface.x+surface.width||p.bottom<surface.y||p.y>surface.y+surface.height),width+' tools do not cover world canvas');
   }
   layouts.push({width,height,scene,panels});
   if(width===1920)await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-'+scene+'.png')});
   if(width===1280&&scene==='draw')await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-draw-1280.png')});
   if(['qte','lock-choice'].includes(scene)){
    check(await page.evaluate(()=>[...document.querySelectorAll('#qte:not([hidden]) *,#lock-choice:not([hidden]) *')].filter(e=>e.clientWidth>0).every(e=>e.scrollWidth<=e.clientWidth+1)),width+' lock panel internal text fits');
    if(width===1280)await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-'+scene+'-1280.png')});
   }
  }
 }
 await page.setViewportSize({width:1920,height:1080});
 await page.goto(url+'?capture=1&scene=draw&alert=1&topic='+encodeURIComponent('비 오는 날 우산을 잃어버린 고양이와 그 친구들'));await page.evaluate(()=>document.fonts.ready);
 check(await page.evaluate(()=>{const a=document.querySelector('.toast').getBoundingClientRect(),s=document.getElementById('painting').getBoundingClientRect();return a.left>s.right}),'long topic alert stays beside world canvas');
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-alert.png')});
 await page.goto(url+'?capture=1&scene=review');await page.evaluate(()=>document.fonts.ready);
 await page.locator('#score').fill('8');await page.locator('#submit-review').click();
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-review-next.png')});
 await page.goto(url+'?capture=1&scene=qte');await page.evaluate(()=>document.fonts.ready);
 for(const k of (await state()).qteKeys.slice(0,4))await page.keyboard.press(k);
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-qte-progress.png')});
 await page.keyboard.press('a');await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-lock-retry.png')});
 await page.goto(url+'?capture=1&scene=lock-choice&kind=doorlock');await page.evaluate(()=>document.fonts.ready);
 await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-doorlock-choice.png')});
 await page.goto(url+'?scene=qte');await page.evaluate(()=>document.fonts.ready);for(const k of (await state()).qteKeys.slice(0,4))await page.keyboard.press(k);await page.waitForTimeout(900);
 check(Number((await page.locator('#qte-seconds').textContent()).replace('초',''))<5,'QTE countdown is visible');
 await page.evaluate(()=>document.body.classList.add('capture'));await page.screenshot({path:path.join(__dirname,'ingame-hud-v6-qte-progress.png')});
 check(errors.length===0,'no browser JavaScript errors');
 fs.writeFileSync(path.join(__dirname,'verification-v6.json'),JSON.stringify({checks,errors,layouts},null,2));
 console.log(JSON.stringify({checks:checks.length,failed:checks.filter(c=>!c.passed),errors}));await browser.close();
})().catch(e=>{console.error(e);process.exit(1)});
