// node render-hud-v8.cjs <bundled node_modules>
// Browser-rasterize our own vector primitives, preserving alpha. No source game texture edits.
const path=require('path'),{pathToFileURL}=require('url');
const {chromium}=require(path.join(process.argv[2],'playwright'));
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--allow-file-access-from-files']});
 try{
  const page=await browser.newPage({viewport:{width:1920,height:1080}});
  for(const scene of ['draw','review','menu','qte']){
   await page.goto(pathToFileURL(path.join(__dirname,'ingame-hud-prototype.html')).href+'?capture=1&sample=1&scene='+scene);
   await page.evaluate(()=>document.fonts.ready);
   if(scene==='qte')for(const k of await page.evaluate(()=>hudQA.getState().qteKeys.slice(0,4)))await page.keyboard.press(k);
   await page.screenshot({path:path.join(__dirname,'ingame-hud-v8-'+scene+'-sample.png')});
   if(scene==='draw')await page.locator('#drawing-rail').screenshot({path:path.join(__dirname,'ingame-hud-v8-palette-detail.png')});
  }
  for(const [name,width,height]of [['wood-frame',320,160],['paper-frame',320,160],['palette',320,300]]){
   await page.setViewportSize({width:width*2,height:height*2});
   await page.goto(pathToFileURL(path.join(__dirname,'v8-art',name+'.svg')).href);
   await page.locator('svg').evaluate((e,size)=>{e.style.width=size.width+'px';e.style.height=size.height+'px'}, {width:width*2,height:height*2});
   await page.screenshot({path:path.join(__dirname,'v8-art',name+'@2x.png'),omitBackground:true});
  }
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exit(1)});
