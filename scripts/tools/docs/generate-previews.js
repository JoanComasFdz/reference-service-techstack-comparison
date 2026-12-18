#!/usr/bin/env node
// Regenerates the preview images that the performance tester's slice READMEs show:
// how-it-works-preview-light.webp and how-it-works-preview-dark.webp, next to each how-it-works.html.
// A preview is the page's first diagram (the first .panel after the first <h2>, "The big picture"),
// captured with reduced motion so the image doesn't depend on when the animation was caught.
//
// Needs Node.js and Playwright with Chromium (npm install -g playwright && npx playwright install chromium).
// Usage, from anywhere: node scripts/tools/docs/generate-previews.js [Slice ...]   (default: every slice)

const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const SRC = path.resolve(__dirname, '../../../performance-tester-dotnet/src');
const VIEWPORT = { width: 1000, height: 800 };
const WEBP_QUALITY = 0.9; // lossy; text stays sharp, a preview stays well under 100 KB

const slices = process.argv.length > 2
  ? process.argv.slice(2)
  : fs.readdirSync(SRC)
      .filter((d) => fs.existsSync(path.join(SRC, d, 'how-it-works.html')))
      .map((d) => d.replace(/^PerformanceTester\./, ''));

(async () => {
  const browser = await chromium.launch();
  let failed = false;
  for (const slice of slices) {
    const dir = path.join(SRC, `PerformanceTester.${slice}`);
    const page = path.join(dir, 'how-it-works.html');
    if (!fs.existsSync(page)) {
      console.error(`${slice}: no ${page}`);
      failed = true;
      continue;
    }
    for (const colorScheme of ['light', 'dark']) {
      const tab = await browser.newPage({ viewport: VIEWPORT, colorScheme, reducedMotion: 'reduce', deviceScaleFactor: 1 });
      const errors = [];
      tab.on('pageerror', (e) => errors.push(e.message));
      await tab.goto('file://' + page);
      await tab.waitForTimeout(500);
      const panel = await tab.evaluateHandle(() => {
        let e = document.querySelector('h2');
        while (e && !e.classList.contains('panel')) e = e.nextElementSibling;
        return e;
      });
      if (!panel.asElement()) {
        console.error(`${slice}: no .panel after the first <h2>`);
        failed = true;
        await tab.close();
        continue;
      }
      const png = await panel.asElement().screenshot({ type: 'png' });
      // Chromium encodes WebP itself: no image tool to install.
      const webp = await tab.evaluate(async ({ b64, quality }) => {
        const img = new Image();
        img.src = 'data:image/png;base64,' + b64;
        await img.decode();
        const canvas = document.createElement('canvas');
        canvas.width = img.width;
        canvas.height = img.height;
        canvas.getContext('2d').drawImage(img, 0, 0);
        return canvas.toDataURL('image/webp', quality).split(',')[1];
      }, { b64: png.toString('base64'), quality: WEBP_QUALITY });
      const out = path.join(dir, `how-it-works-preview-${colorScheme}.webp`);
      fs.writeFileSync(out, Buffer.from(webp, 'base64'));
      if (errors.length) {
        console.error(`${slice} (${colorScheme}): page errors: ${errors.join('; ')}`);
        failed = true;
      }
      console.log(`${path.relative(path.resolve(__dirname, '../../..'), out)}  ${Math.round(fs.statSync(out).size / 1024)} KB`);
      await tab.close();
    }
  }
  await browser.close();
  process.exit(failed ? 1 : 0);
})();
