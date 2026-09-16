// Composition examples; verify-hud-v7.cjs renders the unpainted baseline.
const path=require('path'),fs=require('fs'),{pathToFileURL}=require('url');
const {chromium}=require(path.join(process.argv[2],'playwright'));
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files/Google/Chrome/Application/chrome.exe',args:['--allow-file-access-from-files']});
 try{
  const page=await browser.newPage({viewport:{width:1920,height:1080}});
  // Keep historical v7 outputs reproducible after the active entry point advances.
  await page.route('**/ingame-hud-prototype.html*',route=>route.fulfill({contentType:'text/html',body:fs.readFileSync(path.join(__dirname,'ingame-hud-prototype.html'),'utf8').replaceAll('hud-v8','hud-v7').replace('<small>휠로 조절</small>','<small>휠</small>')}));
  page.on('pageerror',e=>{throw e});
  for(const scene of ['draw','review']){
   await page.goto(pathToFileURL(path.join(__dirname,'ingame-hud-prototype.html')).href+'?capture=1&sample=1&scene='+scene);
   await page.evaluate(()=>document.fonts.ready);
   await page.screenshot({path:path.join(__dirname,'ingame-hud-v7-'+scene+'-sample.png')});
  }
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exit(1)});
