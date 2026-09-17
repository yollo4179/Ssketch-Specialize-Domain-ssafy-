// Rasterize the approved code-native v8 artwork. No project UI textures are reused.
// node export-unity-ui-assets.cjs <bundled node_modules>
const fs = require('fs');
const path = require('path');
const { chromium } = require(path.join(process.argv[2], 'playwright'));
const output = path.resolve(__dirname, '../../../../Assets/Game/UI/Shared/Textures/Woodland');
const html = fs.readFileSync(path.join(__dirname, 'ingame-hud-prototype.html'), 'utf8');
const sprites = [];
const svg = (w, h, body) => `<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;

(async () => {
  fs.mkdirSync(output, { recursive: true });
  const browser = await chromium.launch({ headless: true, executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe' });
  try {
    const page = await browser.newPage({ deviceScaleFactor: 2 });
    async function emit(name, width, height, body, border = 0, kind = 'Simple') {
      await page.setViewportSize({ width, height });
      await page.setContent(`<style>html,body{margin:0;background:transparent;overflow:hidden}svg{display:block;width:100%;height:100%}*{box-sizing:border-box}</style>${body}`);
      await page.screenshot({ path: path.join(output, name + '.png'), omitBackground: true });
      const alpha = await page.evaluate(async () => {
        const s = document.querySelector('svg');
        if (!s) return null;
        const img = new Image();
        img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(new XMLSerializer().serializeToString(s));
        await img.decode();
        const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
        const x = c.getContext('2d'); x.drawImage(img, 0, 0);
        return x.getImageData(0, 0, 1, 1).data[3];
      });
      sprites.push({ name, width: width * 2, height: height * 2, border: border * 2, kind, cornerAlpha: alpha });
    }
    for (const [name, w, h, border] of [['wood-frame',320,160,20],['paper-frame',320,160,18],['palette',320,300,0]]) {
      await emit(name,w,h,fs.readFileSync(path.join(__dirname,'v8-art',name+'.svg'),'utf8'),border,border?'Sliced':'Simple');
    }
    const colors = ['#1f1c21','#d12e29','#f28c2e','#f2d147','#5c9952','#4d80d9','#8c59b3','#fafaf5'];
    const colorNames = ['black','red','orange','yellow','green','blue','purple','white'];
    for (let i=0;i<colors.length;i++) {
      // Same asymmetrical paint silhouette, separate from the board and key labels.
      await emit('paint-'+colorNames[i],50,48,svg(50,48,`<path d="M25 2C39 1 48 10 48 22S39 46 26 46 2 39 2 24 10 2 25 2Z" fill="${colors[i]}" stroke="#806444" stroke-width="3"/><path d="M8 25C7 12 15 6 27 6" fill="none" stroke="#fff" stroke-opacity=".15" stroke-width="4" stroke-linecap="round"/>`));
    }
    await emit('paint-selected-ring',66,64,svg(66,64,'<path d="M33 2C52 1 64 14 64 30S52 62 34 62 2 52 2 33 13 2 33 2Z" fill="none" stroke="#fff2cb" stroke-width="4"/>'));
    const panels = [
      ['keycap','#fff6df','#978463',6,2,3],
      ['tool-normal','#e6d9b9','#ad9872',9,2,4],
      ['tool-selected','#ebce92','#b05f43',9,3,4],
      ['qte-pending','#9ea3ae','#6b655c',5,2,4],
      ['qte-done','#5cc773','#3f8150',5,2,4],
      ['qte-next','#ffdb52','#996b2e',5,2,4],
      ['button-primary','#aa6243','#6d4531',8,2,4],
      ['inset','#ebe0c2','#ad9872',7,2,2],
    ];
    for (const [name,fill,stroke,r,b,bottom] of panels) {
      await emit(name,48,48,svg(48,48,`<rect x="1" y="1" width="46" height="46" rx="${r}" fill="${stroke}"/><rect x="${b}" y="${b}" width="${48-b*2}" height="${48-b-bottom}" rx="${r-b+1}" fill="${fill}"/>`),12,'Sliced');
    }
    await emit('rounded-white',24,24,svg(24,24,'<rect x="0" y="0" width="24" height="24" rx="6" fill="white"/>'),6,'Sliced');
    await emit('circle-white',32,32,svg(32,32,'<circle cx="16" cy="16" r="16" fill="white"/>'));
    for (const match of html.matchAll(/<symbol id="i-([^"]+)" viewBox="0 0 48 48">([\s\S]*?)<\/symbol>/g)) {
      await emit('icon-'+match[1],48,48,svg(48,48,match[2].replaceAll('currentColor','#ffffff')));
    }
    const extraIcons = {
      home: '<path d="m5 23 19-17 19 17M11 20v23h26V20M20 43V29h8v14"/>',
      key: '<circle cx="14" cy="17" r="9"/><path d="m21 24 20 20m-9-9 6-6m-1 11 6-6"/>',
      users: '<circle cx="18" cy="14" r="8"/><path d="M4 41v-7c0-14 28-14 28 0v7M34 7c12 0 12 17 0 17m3 4c7 2 8 8 7 13"/>',
      mic: '<rect x="17" y="4" width="14" height="26" rx="7"/><path d="M10 22v3c0 19 28 19 28 0v-3M24 39v6m-9 0h18"/>',
      'mic-muted': '<path d="M18 17V11c0-10 13-10 13 0v15M11 24c0 17 24 18 27 3M24 38v7m-9 0h18M4 4l40 40"/>',
      chevron: '<path d="m10 17 14 14 14-14"/>',
      refresh: '<path d="M38 17A16 16 0 0 0 9 14m1 18a16 16 0 0 0 29 2M28 17h12V5M20 32H8v12"/>',
      camera: '<path d="M5 13h9l4-7h12l4 7h9v29H5Z"/><circle cx="24" cy="27" r="9"/>'
    };
    for (const [name,body] of Object.entries(extraIcons))
      await emit('icon-'+name,48,48,svg(48,48,`<g fill="none" stroke="white" stroke-width="3.5" stroke-linecap="round" stroke-linejoin="round">${body}</g>`));
    fs.writeFileSync(path.join(output,'sprites.json'),JSON.stringify({ version:2,source:'SSketch v9 / develop bfd56c7b',pixelsPerUnit:200,canvasReferencePixelsPerUnit:100,sprites },null,2)+'\n');
    if (sprites.length !== 42) throw new Error('Unexpected sprite count: '+sprites.length);
    console.log(JSON.stringify({output,count:sprites.length,opaqueCornerErrors:sprites.filter(s=>s.cornerAlpha!==0).map(s=>s.name)},null,2));
  } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exit(1); });
