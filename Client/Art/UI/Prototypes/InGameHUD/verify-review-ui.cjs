// node verify-review-ui.cjs <node_modules> [--include-crayon]
const fs=require('fs'),path=require('path'),{pathToFileURL}=require('url');
const {chromium}=require(path.join(process.argv[2],'playwright'));
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--allow-file-access-from-files']});
 const page=await browser.newPage(),checks=[],errors=[];
 page.on('pageerror',e=>errors.push(e.message));
 const check=(v,name)=>{checks.push({name,passed:!!v});if(!v)throw Error(name+' '+errors.join(';'))};
 try{
 const files=['ingame-hud-prototype.html'];
 if(process.argv.includes('--include-crayon'))files.push('ingame-hud-crayon-example.html');
 for(const file of files){
  for(const width of [1280,1920,2560]){
   await page.setViewportSize({width,height:width*9/16});
   await page.goto(pathToFileURL(path.join(__dirname,file)).href+'?scene=review&sample=1&capture=1');
   await page.evaluate(()=>document.fonts.ready);
   check(await page.locator('#next-review,#previous-review,#review-mode,#close-review').count()===0,file+' obsolete controls removed');
   check(await page.locator('#comment').getAttribute('maxlength')==='60','60 character contract');
   await page.locator('#score').fill('8');await page.locator('#comment').fill('그림의 색감과 따뜻한 분위기가 마음에 들어요. '.repeat(3).slice(0,60));
   check((await page.locator('#comment-count').textContent()).endsWith('/ 60'),'counter updates');
   const bounds=await page.evaluate(()=>{
    const card=document.querySelector('#review-card').getBoundingClientRect();
    const issues=[];
    for(const sel of ['h2','.review-art','canvas','.score-value','#score','#comment','#comment-count','#submit-review','#review-feedback','.review-form small']){
     const e=document.querySelector('#review-card '+sel),r=e.getBoundingClientRect();
     if(r.left<card.left||r.right>card.right+1||r.top<card.top||r.bottom>card.bottom+1)issues.push(sel);
    }
    if(card.left<0||card.right>innerWidth||card.top<0||card.bottom>innerHeight)issues.push('screen');
    return issues;
   });
   check(bounds.length===0,'layout '+file+' '+width+': '+bounds);
   if(file==='ingame-hud-prototype.html'){
    await page.screenshot({path:path.join(__dirname,'review-current-'+width+'.png')});
    if(width===1920){const data=await page.locator('#review-painting').evaluate(c=>c.toDataURL());fs.writeFileSync(path.join(__dirname,'review-sample-painting.png'),Buffer.from(data.split(',')[1],'base64'));}
   }
   await page.locator('#submit-review').click();
   check(await page.evaluate(()=>hudQA.getState().scene==='morning'&&hudQA.getState().slot===0&&hudQA.getState().reviewed===1),'submit closes without navigation');
   await page.keyboard.press('e');
   check(await page.locator('#score').inputValue()==='8'&&await page.locator('#submit-review').textContent()==='평가 수정','reopen restores submitted values');
   await page.locator('#comment').fill('저장하지 않은 변경');await page.keyboard.press('Escape');
   check(await page.evaluate(()=>hudQA.getState().scene==='morning'),'Escape closes while typing');
   await page.keyboard.press('e');check((await page.locator('#comment').inputValue())!=='저장하지 않은 변경','unsubmitted edits discarded');
  }
 }
 check(errors.length===0,'no browser errors');
 fs.writeFileSync(path.join(__dirname,'review-browser-verification.json'),JSON.stringify({checks,errors},null,2));
 console.log(checks.length+' checks passed');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
